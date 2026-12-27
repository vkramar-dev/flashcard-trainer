using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using KramarDev.FlashcardTrainer.BIZ.Core;
using KramarDev.FlashcardTrainer.IBIZ.Core;
using KramarDev.FlashcardTrainer.IBIZ.Core.Dto;
using KramarDev.FlashcardTrainer.IDAL.Learning.Dto;

namespace KramarDev.FlashcardTrainer.UnitTests;

public sealed class SetsServiceTests : IDisposable
{
    private const string UserName = "learner@example.test";

    private readonly FakeSetsUnitOfWork _unitOfWork = new();
    private readonly SetsService _service;

    public SetsServiceTests()
    {
        _service = new SetsService(_unitOfWork);
    }

    [Theory]
    [InlineData(0, 0, 100, true)]
    [InlineData(999_900, 0, 100, true)]
    [InlineData(999_900, 0, 101, false)]
    [InlineData(1_000_000, 100, 100, true)]
    [InlineData(1_000_000, 100, 101, false)]
    [InlineData(1_000_000, 100, 99, true)]
    [InlineData(1_100_000, 100, 99, true)]
    [InlineData(1_100_000, 100, 100, true)]
    [InlineData(1_100_000, 100, 101, false)]
    public void EnsureWithinAccountLimit_AllowsOnlyChangesThatFitOrDoNotGrow(
        long accountUsedBefore, long usedBefore, long usedAfter, bool allowed)
    {
        Exception error = Record.Exception(
            () => SetsService.EnsureWithinAccountLimit(accountUsedBefore, usedBefore, usedAfter));

        if (allowed)
        {
            Assert.Null(error);
        }
        else
        {
            Assert.IsType<AccountLimitException>(error);
        }
    }

    [Fact]
    public async Task GetSets_ReturnsAllFieldsAndHidesCharactersFromTheClient()
    {
        DateTime created = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        _unitOfWork.Set = new SetDto
        {
            Id = "set",
            SetName = "Animals",
            TotalCards = 9,
            LearntCards = 4,
            Created = created,
            Modified = created.AddDays(1),
            LastTrained = created.AddDays(2),
            UsedCharacters = 77
        };

        FullSetDto set = Assert.Single(await _service.GetSetsAsync(UserName, CancellationToken.None));

        Assert.Equal("set", set.Id);
        Assert.Equal("Animals", set.Name);
        Assert.Equal(9, set.TotalCards);
        Assert.Equal(4, set.LearntCards);
        Assert.Equal(created, set.Created);
        Assert.Equal(created.AddDays(1), set.Modified);
        Assert.Equal(created.AddDays(2), set.LastTrained);
        Assert.Equal(77, set.UsedCharacters);
        Assert.DoesNotContain("UsedCharacters", JsonSerializer.Serialize(set), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetSetWithCards_ReturnsCardsInRepositoryOrder()
    {
        AddSetWithTwoCards();

        SetWithCardsDto set = await _service.GetSetWithCardsAsync(UserName, "set", CancellationToken.None);

        Assert.Equal("set", set.Id);
        Assert.Equal("Animals", set.Name);
        Assert.Equal(["1", "2"], set.Cards.Select(card => card.Id));
        Assert.Equal(["owl", "cat"], set.Cards.Select(card => card.Front));
        Assert.Equal(["сова", null], set.Cards.Select(card => card.Back));
    }

    [Fact]
    public async Task GetSetWithCards_UnknownSet_ReturnsNull()
    {
        Assert.Null(await _service.GetSetWithCardsAsync(UserName, "other", CancellationToken.None));
    }

    [Fact]
    public async Task Export_ReturnsNameAndCards()
    {
        AddSetWithTwoCards();

        ExportDataDto data = await _service.ExportAsync(UserName, "set", CancellationToken.None);

        Assert.Equal("Animals", data.Name);
        Assert.Equal(["owl", "cat"], data.Cards.Select(card => card.Front));
        Assert.Equal(["сова", null], data.Cards.Select(card => card.Back));
    }

    [Fact]
    public async Task Export_UnknownSet_Throws()
    {
        await Assert.ThrowsAsync<NotFoundException>(
            () => _service.ExportAsync(UserName, "other", CancellationToken.None));
    }

    [Fact]
    public async Task GetStorageUsage_ReturnsUsedCharactersAndLimit()
    {
        _unitOfWork.UsedCharacters = 1234;

        StorageUsageDto usage = await _service.GetStorageUsageAsync(UserName, CancellationToken.None);

        Assert.Equal(1234, usage.UsedCharacters);
        Assert.Equal(1_000_000, usage.CharacterLimit);
    }

    [Theory]
    [InlineData("set", 1)]
    [InlineData("other", 0)]
    public async Task DeleteSet_ReturnsNumberOfDeletedSets(string setId, int expected)
    {
        AddSetWithTwoCards();

        Assert.Equal(expected, await _service.DeleteSetAsync(UserName, setId, CancellationToken.None));
    }

    [Fact]
    public async Task UpdateCardSide_Front_SavesTrimmedTextInOneTransaction()
    {
        AddCard();

        CardDto card = await UpdateAsync(isFrontSide: true, "  eagle owl ");

        Assert.Equal("card", card.Id);
        Assert.Equal("eagle owl", card.Front);
        Assert.Equal("сова", card.Back);
        Assert.Equal("eagle owl", _unitOfWork.SavedCard.FrontSide);
        Assert.Equal("сова", _unitOfWork.SavedCard.BackSide);
        Assert.Equal(6, _unitOfWork.SavedDelta);
        Assert.Equal(
            ["begin", "lock", "read card", "read usage", "save 1", "save set set", "commit"],
            _unitOfWork.Calls);
    }

    [Fact]
    public async Task UpdateCardSide_Back_KeepsSpacesAndAllowsEmptyText()
    {
        AddCard();

        Assert.Equal(" a ", (await UpdateAsync(isFrontSide: false, " a ")).Back);
        Assert.Equal(-1, _unitOfWork.SavedDelta);

        Assert.Equal("", (await UpdateAsync(isFrontSide: false, "")).Back);
        Assert.Equal(-4, _unitOfWork.SavedDelta);
        Assert.Equal("owl", _unitOfWork.SavedCard.FrontSide);
    }

    [Fact]
    public async Task UpdateCardSide_CardWithoutBack_ReturnsEmptyBack()
    {
        _unitOfWork.Card = new CardTextDto { Id = "card", SetId = "set", FrontSide = "owl" };

        Assert.Equal("", (await UpdateAsync(isFrontSide: true, "cat")).Back);
        Assert.Null(_unitOfWork.SavedCard.BackSide);
    }

    [Theory]
    [InlineData(true, null)]
    [InlineData(false, null)]
    [InlineData(true, "")]
    [InlineData(true, "   ")]
    public async Task UpdateCardSide_MissingText_IsRejectedWithoutTransaction(bool isFrontSide, string text)
    {
        AddCard();

        await Assert.ThrowsAsync<ValidationException>(() => UpdateAsync(isFrontSide, text));
        Assert.Empty(_unitOfWork.Calls);
    }

    [Theory]
    [InlineData(true, 200)]
    [InlineData(false, 500)]
    public async Task UpdateCardSide_LimitsTextLength(bool isFrontSide, int maxLength)
    {
        AddCard();

        await UpdateAsync(isFrontSide, new string('x', maxLength));
        await Assert.ThrowsAsync<ValidationException>(
            () => UpdateAsync(isFrontSide, new string('x', maxLength + 1)));
    }

    [Fact]
    public async Task UpdateCardSide_UnknownCard_RollsBack()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => UpdateAsync(isFrontSide: true, "cat"));
        Assert.Equal(["begin", "lock", "read card", "rollback"], _unitOfWork.Calls);
    }

    [Fact]
    public async Task UpdateCardSide_AccountIsFull_SavesOnlyTextThatIsNotLonger()
    {
        AddCard();
        _unitOfWork.UsedCharacters = 1_000_000;

        AccountLimitException error = await Assert.ThrowsAsync<AccountLimitException>(
            () => UpdateAsync(isFrontSide: true, "owls"));

        Assert.Equal((1_000_000, 1_000_001), (error.Limit, error.Used));
        Assert.Null(_unitOfWork.SavedCard);
        Assert.Equal("rollback", _unitOfWork.Calls[^1]);

        Assert.Equal("cat", (await UpdateAsync(isFrontSide: true, "cat")).Front);
    }

    [Fact]
    public async Task UpdateCardSide_FrontAlreadyExists_ThrowsDuplicateFront()
    {
        AddCard();
        AddCardsOfTheSet();

        DuplicateFrontException error = await Assert.ThrowsAsync<DuplicateFrontException>(
            () => UpdateAsync(isFrontSide: true, " CAT "));

        Assert.Equal("CAT", error.Front);
        Assert.Null(_unitOfWork.SavedCard);
        Assert.Equal("rollback", _unitOfWork.Calls[^1]);
    }

    [Theory]
    [InlineData(true, "OWL")]
    [InlineData(false, "cat")]
    public async Task UpdateCardSide_OwnFrontInAnotherCaseOrBackLikeAnotherFront_IsAllowed(
        bool isFrontSide, string text)
    {
        AddCard();
        AddCardsOfTheSet();

        await UpdateAsync(isFrontSide, text);

        Assert.Equal(text, isFrontSide ? _unitOfWork.SavedCard.FrontSide : _unitOfWork.SavedCard.BackSide);
    }

    [Fact]
    public async Task UpdateCardSide_AfterConflicts_StartsAgain()
    {
        AddCard();
        _unitOfWork.Conflicts = 2;

        await UpdateAsync(isFrontSide: true, "cat");

        Assert.Equal(
            [
                "begin", "lock", "rollback",
                "begin", "lock", "rollback",
                "begin", "lock", "read card", "read usage", "save 1", "save set set", "commit"
            ],
            _unitOfWork.Calls);
    }

    public void Dispose()
    {
        _unitOfWork.Dispose();
    }

    private Task<CardDto> UpdateAsync(bool isFrontSide, string text)
    {
        UpdateCardSideDto change = new UpdateCardSideDto { IsFrontSide = isFrontSide, Text = text };
        return _service.UpdateCardSideAsync(UserName, "card", change, CancellationToken.None);
    }

    private void AddCardsOfTheSet()
    {
        _unitOfWork.SetCards =
        [
            new LearningCardDto { Id = "card", FrontSide = "owl", BackSide = "сова" },
            new LearningCardDto { Id = "other", FrontSide = "cat", BackSide = "кот" }
        ];
    }

    private void AddCard()
    {
        _unitOfWork.Card = new CardTextDto
        {
            Id = "card",
            SetId = "set",
            FrontSide = "owl",
            BackSide = "сова"
        };
    }

    private void AddSetWithTwoCards()
    {
        _unitOfWork.Set = new SetDto { Id = "set", SetName = "Animals" };
        _unitOfWork.SetCards =
        [
            new LearningCardDto { Id = "1", FrontSide = "owl", BackSide = "сова" },
            new LearningCardDto { Id = "2", FrontSide = "cat" }
        ];
    }
}
