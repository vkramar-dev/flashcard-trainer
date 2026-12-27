using System.ComponentModel.DataAnnotations;
using KramarDev.FlashcardTrainer.BIZ.Core;
using KramarDev.FlashcardTrainer.IBIZ.Core;
using KramarDev.FlashcardTrainer.IBIZ.Core.Dto;
using KramarDev.FlashcardTrainer.IDAL.Learning.Dto;

namespace KramarDev.FlashcardTrainer.UnitTests;

public sealed class SetsSavingTests : IDisposable
{
    private const string UserName = "learner@example.test";

    private static readonly DateTime _created = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);

    private readonly FakeSetsUnitOfWork _unitOfWork = new();
    private readonly SetsService _service;

    public SetsSavingTests()
    {
        _service = new SetsService(_unitOfWork);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task Save_WithoutId_CreatesSetWithCards(string id)
    {
        FullSetDto set = await SaveAsync(id, "Animals", Card(null, "owl", "сова"), Card(null, "cat", null));

        Assert.Equal("created", set.Id);
        Assert.Equal("Animals", set.Name);
        Assert.Equal(2, set.TotalCards);
        Assert.Equal(0, set.LearntCards);
        Assert.Equal(10, set.UsedCharacters);
        Assert.Equal(set.Created, set.Modified);
        Assert.Null(set.LastTrained);
        Assert.Equal(["owl", "cat"], Fronts());
        Assert.Equal(["begin", "lock", "read usage", "create set", "add 2", "commit"], _unitOfWork.Calls);
    }

    [Fact]
    public async Task Save_NewSetWithoutCards_IsAllowed()
    {
        FullSetDto set = await SaveAsync(null, "Empty");

        Assert.Equal(0, set.TotalCards);
        Assert.Equal(["begin", "lock", "read usage", "create set", "commit"], _unitOfWork.Calls);
    }

    [Fact]
    public async Task Save_ExistingSet_DeletesUpdatesAndAddsInThisOrder()
    {
        AddSet();

        FullSetDto set = await SaveAsync(
            "set", "Birds", Card("2", "eagle", "орёл"), Card("3", "dog", "собака"), Card(null, "owl", "сова"));

        Assert.Equal("set", set.Id);
        Assert.Equal("Birds", set.Name);
        Assert.Equal(3, set.TotalCards);
        // Card 1 was learnt and is deleted, card 3 is learnt and stays.
        Assert.Equal(1, set.LearntCards);
        Assert.Equal(25, set.UsedCharacters);
        Assert.Equal(_created, set.Created);
        Assert.True(set.Modified > _created);
        Assert.Equal(["eagle", "dog", "owl"], Fronts());
        Assert.Equal(
            ["begin", "lock", "read usage", "delete except 2", "save 1", "add 1", "update set", "commit"],
            _unitOfWork.Calls);
    }

    [Fact]
    public async Task Save_SameCards_ChangesOnlyTheSet()
    {
        AddSet();

        await SaveAsync("set", "Birds", Card("1", "owl", "сова"), Card("2", "cat", "кот"), Card("3", "dog", "собака"));

        Assert.Equal(["begin", "lock", "read usage", "update set", "commit"], _unitOfWork.Calls);
    }

    [Fact]
    public async Task Save_UnknownSetOrCard_SavesNothing()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => SaveAsync("other", "Birds"));

        AddSet();
        await Assert.ThrowsAsync<NotFoundException>(() => SaveAsync("set", "Birds", Card("foreign", "a", "b")));

        Assert.Equal("Animals", _unitOfWork.Set.SetName);
        Assert.Equal(["begin", "lock", "rollback", "begin", "lock", "rollback"], _unitOfWork.Calls);
    }

    [Fact]
    public async Task Save_SameCardTwice_IsRejected()
    {
        AddSet();

        await Assert.ThrowsAsync<ValidationException>(
            () => SaveAsync("set", "Birds", Card("1", "a", ""), Card("1", "b", "")));
    }

    [Theory]
    [InlineData(null, "owl", 0)]
    [InlineData("  ", "owl", 0)]
    [InlineData("Animals", null, 0)]
    [InlineData("Animals", "  ", 0)]
    [InlineData("Animals", "owl", 501)]
    public async Task Save_InvalidData_IsRejectedWithoutTransaction(string name, string front, int backLength)
    {
        await Assert.ThrowsAsync<ValidationException>(
            () => SaveAsync(null, name, Card(null, front, new string('x', backLength))));
        Assert.Empty(_unitOfWork.Calls);
    }

    [Fact]
    public async Task Save_TextAtTheLimit_IsAllowed()
    {
        await SaveAsync(null, new string('n', 100), Card(null, new string('f', 200), new string('b', 500)));

        await Assert.ThrowsAsync<ValidationException>(() => SaveAsync(null, new string('n', 101)));
        await Assert.ThrowsAsync<ValidationException>(
            () => SaveAsync(null, "n", Card(null, new string('f', 201), null)));
    }

    [Fact]
    public async Task SaveAndImport_WithoutCardsOrWithEmptyCard_AreRejected()
    {
        await Assert.ThrowsAsync<ValidationException>(() => SaveAsync(null, "Animals", null));
        await Assert.ThrowsAsync<ValidationException>(() => SaveAsync(null, "Animals", [null]));
        await Assert.ThrowsAsync<ValidationException>(() => ImportAsync(true, null));
        await Assert.ThrowsAsync<ValidationException>(() => ImportAsync(true, [null]));
        Assert.Empty(_unitOfWork.Calls);
    }

    [Fact]
    public async Task Save_OverAccountLimit_SavesNothing()
    {
        AddSet();
        _unitOfWork.UsedCharacters = 999_999;

        await Assert.ThrowsAsync<AccountLimitException>(() => SaveAsync(null, "New", Card(null, "ab", null)));
        await Assert.ThrowsAsync<AccountLimitException>(
            () => ImportAsync(true, Card(null, "ab", null)));

        Assert.Equal(["owl", "cat", "dog"], Fronts());
        Assert.DoesNotContain("commit", _unitOfWork.Calls);

        // Replacing three cards with a shorter one frees space.
        Assert.Equal(1, (await ImportAsync(false, Card(null, "ab", null))).Imported);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("set")]
    public async Task Save_SameFrontTwice_ThrowsDuplicateFrontWithoutTransaction(string id)
    {
        AddSet();

        DuplicateFrontException error = await Assert.ThrowsAsync<DuplicateFrontException>(
            () => SaveAsync(id, "Birds", Card(null, "owl", "сова"), Card(null, "OWL", "филин")));

        Assert.Equal("OWL", error.Front);
        Assert.Empty(_unitOfWork.Calls);
    }

    [Fact]
    public async Task Save_FrontOfChangedOrDeletedCard_CanBeUsedAgain()
    {
        AddSet();

        // Cards 1 and 2 swap their fronts, the new card takes the front of the deleted card 3.
        await SaveAsync("set", "Animals", Card("1", "cat", "кот"), Card("2", "owl", "сова"), Card(null, "dog", "пёс"));

        Assert.Equal(["cat", "owl", "dog"], Fronts());
    }

    [Fact]
    public async Task Save_FrontsThatDifferNotOnlyInCase_AreAllowed()
    {
        await SaveAsync(
            null,
            "Words",
            Card(null, "resume", null),
            Card(null, "résumé", null),
            Card(null, "Masse", null),
            Card(null, "Maße", null),
            Card(null, "あ", null),
            Card(null, "ア", null));

        Assert.Equal(6, _unitOfWork.SetCards.Length);
    }

    [Theory]
    [InlineData(true, "Cat")]
    [InlineData(true, "fox")]
    [InlineData(false, "fox")]
    public async Task Import_FrontAlreadyExists_ThrowsDuplicateFrontAndSavesNothing(bool append, string front)
    {
        AddSet();

        DuplicateFrontException error = await Assert.ThrowsAsync<DuplicateFrontException>(
            () => ImportAsync(append, Card(null, "Fox", null), Card(null, front, null)));

        Assert.Equal(front, error.Front);
        Assert.Equal(["begin", "lock", "read usage", "rollback"], _unitOfWork.Calls);
    }

    [Fact]
    public async Task Import_Append_KeepsExistingCards()
    {
        AddSet();

        ImportResultDto result = await ImportAsync(true, Card("ignored", "fox", "лиса"), Card(null, "bee", null));

        Assert.Equal(2, result.Imported);
        Assert.Equal("set", result.Set.Id);
        Assert.Equal("Animals", result.Set.Name);
        Assert.Equal(5, result.Set.TotalCards);
        Assert.Equal(2, result.Set.LearntCards);
        Assert.Equal(32, result.Set.UsedCharacters);
        Assert.Equal(["owl", "cat", "dog", "fox", "bee"], result.Set.Cards.Select(card => card.Front));
        Assert.Equal(["begin", "lock", "read usage", "add 2", "update set", "commit"], _unitOfWork.Calls);
    }

    [Fact]
    public async Task Import_Replace_DeletesExistingCards()
    {
        AddSet();

        ImportResultDto result = await ImportAsync(false, Card(null, "owl", "филин"));

        Assert.Equal(1, result.Imported);
        Assert.Equal(1, result.Set.TotalCards);
        Assert.Equal(0, result.Set.LearntCards);
        Assert.Equal(8, result.Set.UsedCharacters);
        Assert.Equal(["филин"], result.Set.Cards.Select(card => card.Back));
        Assert.Equal(
            ["begin", "lock", "read usage", "delete except 0", "add 1", "update set", "commit"],
            _unitOfWork.Calls);
    }

    [Fact]
    public async Task Import_UnknownSet_Throws()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => ImportAsync(true, Card(null, "owl", null)));
    }

    public void Dispose()
    {
        _unitOfWork.Dispose();
    }

    private static CardDto Card(string id, string front, string back)
    {
        return new CardDto { Id = id, Front = front, Back = back };
    }

    private Task<FullSetDto> SaveAsync(string id, string name, params CardDto[] cards)
    {
        SetWithCardsDto set = new SetWithCardsDto { Id = id, Name = name, Cards = cards };
        return _service.CreateOrUpdateAsync(UserName, set, CancellationToken.None);
    }

    private Task<ImportResultDto> ImportAsync(bool append, params CardDto[] cards)
    {
        return _service.ImportAsync(UserName, "set", append, cards, CancellationToken.None);
    }

    private IEnumerable<string> Fronts()
    {
        return _unitOfWork.SetCards.Select(card => card.FrontSide);
    }

    private void AddSet()
    {
        _unitOfWork.Set = new SetDto
        {
            Id = "set",
            SetName = "Animals",
            Created = _created,
            Modified = _created,
            TotalCards = 3,
            LearntCards = 2,
            UsedCharacters = 22
        };
        _unitOfWork.SetCards =
        [
            new LearningCardDto { Id = "1", FrontSide = "owl", BackSide = "сова", IsLearnt = true },
            new LearningCardDto { Id = "2", FrontSide = "cat", BackSide = "кот" },
            new LearningCardDto { Id = "3", FrontSide = "dog", BackSide = "собака", IsLearnt = true }
        ];
    }
}
