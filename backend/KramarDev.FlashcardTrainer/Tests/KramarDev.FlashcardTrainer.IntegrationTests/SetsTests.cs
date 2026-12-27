using System.Net;
using KramarDev.FlashcardTrainer.IBIZ.Core.Dto;

namespace KramarDev.FlashcardTrainer.IntegrationTests;

public sealed class SetsTests
{
    private readonly TestApp _app;

    public SetsTests(TestApp app)
    {
        _app = app;
    }

    [Fact]
    public async Task Update_ChangesDeletesAndAddsCardsAndKeepsProgress()
    {
        using ApiUser user = await _app.SignInNewUserAsync();
        SetWithCardsDto set = await user.CreateSetAsync(
            "Animals", ApiUser.Card("owl", "сова"), ApiUser.Card("cat", "кот"), ApiUser.Card("dog", "собака"));
        CardDto owl = set.Cards[0];
        await LearnAsync(user, owl.Id);
        await LearnAsync(user, set.Cards[1].Id);

        using HttpResponseMessage response = await user.SaveSetAsync(
            set.Id,
            "Birds",
            ApiUser.Card("owl", "филин", owl.Id),
            ApiUser.Card("eagle", "орёл"));
        FullSetDto saved = await ApiUser.ReadAsync<FullSetDto>(response);

        Assert.Equal(("Birds", 2, 1), (saved.Name, saved.TotalCards, saved.LearntCards));
        Assert.Equal(saved, Assert.Single(await user.GetSetsAsync()));
        Assert.Equal(17, await user.GetUsedCharactersAsync());

        SetWithCardsDto read = await user.GetSetAsync(set.Id);
        Assert.Equal([("owl", "филин"), ("eagle", "орёл")], Texts(read.Cards));
        Assert.Equal(owl.Id, read.Cards[0].Id);

        // The answers belong to the card, not to its text.
        SetStatisticsDto statistics = Assert.Single(await user.GetStatisticsAsync());
        Assert.Equal((2, 1, 3), (statistics.TotalCards, statistics.LearntCards, statistics.TotalCardsShown));
    }

    [Fact]
    public async Task Delete_RemovesSetWithCardsAndKeepsOtherSets()
    {
        using ApiUser user = await _app.SignInNewUserAsync();
        SetWithCardsDto deleted = await user.CreateSetAsync("Deleted", ApiUser.Card("owl", "сова"));
        SetWithCardsDto kept = await user.CreateSetAsync("Kept", ApiUser.Card("cat", "кот"));

        Assert.Equal(1, await user.DeleteSetAsync(deleted.Id));
        Assert.Equal(0, await user.DeleteSetAsync(deleted.Id));

        Assert.Equal(kept.Id, Assert.Single(await user.GetSetsAsync()).Id);
        Assert.Equal(6, await user.GetUsedCharactersAsync());
        using HttpResponseMessage answer = await user.AnswerAsync(deleted.Cards[0].Id, true);
        Assert.Equal(HttpStatusCode.NotFound, answer.StatusCode);
    }

    [Fact]
    public async Task Import_AppendsOrReplacesCards()
    {
        using ApiUser user = await _app.SignInNewUserAsync();
        SetWithCardsDto set = await user.CreateSetAsync("Animals", ApiUser.Card("owl", "сова"));
        await LearnAsync(user, set.Cards[0].Id);

        using HttpResponseMessage append = await user.ImportAsync(
            set.Id, append: true, ApiUser.Card("cat", "кот"), ApiUser.Card("dog", "собака"));
        ImportResultDto appended = await ApiUser.ReadAsync<ImportResultDto>(append);

        Assert.Equal((2, 3, 1), (appended.Imported, appended.Set.TotalCards, appended.Set.LearntCards));
        Assert.Equal([("owl", "сова"), ("cat", "кот"), ("dog", "собака")], Texts(appended.Set.Cards));
        Assert.Equal(22, await user.GetUsedCharactersAsync());

        using HttpResponseMessage replace = await user.ImportAsync(
            set.Id, append: false, ApiUser.Card("eagle", "орёл"));
        ImportResultDto replaced = await ApiUser.ReadAsync<ImportResultDto>(replace);

        Assert.Equal((1, 1, 0), (replaced.Imported, replaced.Set.TotalCards, replaced.Set.LearntCards));
        Assert.Equal(9, await user.GetUsedCharactersAsync());

        ExportDataDto exported = await user.GetAsync<ExportDataDto>($"api/sets/{set.Id}/export");
        ExportCardDto card = Assert.Single(exported.Cards);
        Assert.Equal(("Animals", "eagle", "орёл"), (exported.Name, card.Front, card.Back));
    }

    [Fact]
    public async Task RepeatedFront_IsRejectedIgnoringCase()
    {
        using ApiUser user = await _app.SignInNewUserAsync();
        SetWithCardsDto set = await user.CreateSetAsync(
            "Animals", ApiUser.Card("owl", "сова"), ApiUser.Card("cat", "кот"));

        using HttpResponseMessage save = await user.SaveSetAsync(
            set.Id, "Animals", ApiUser.Card("dog", "собака"), ApiUser.Card("DOG", "пёс"));
        using HttpResponseMessage import = await user.ImportAsync(set.Id, append: true, ApiUser.Card("Owl", "сова"));
        using HttpResponseMessage edit = await user.EditCardAsync(set.Cards[1].Id, isFrontSide: true, "OWL");

        Assert.Equal(HttpStatusCode.Conflict, save.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, import.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, edit.StatusCode);
        Assert.Equal([("owl", "сова"), ("cat", "кот")], Texts((await user.GetSetAsync(set.Id)).Cards));
    }

    [Fact]
    public async Task SetOfAnotherUser_CannotBeReadOrChanged()
    {
        using ApiUser owner = await _app.SignInNewUserAsync();
        using ApiUser stranger = await _app.SignInNewUserAsync();
        SetWithCardsDto set = await owner.CreateSetAsync("Private", ApiUser.Card("owl", "сова"));
        CardDto card = set.Cards[0];

        using HttpResponseMessage read = await stranger.GetAsync($"api/sets/set-with-cards?setId={set.Id}");
        using HttpResponseMessage export = await stranger.GetAsync($"api/sets/{set.Id}/export");
        using HttpResponseMessage save = await stranger.SaveSetAsync(set.Id, "Stolen", ApiUser.Card("a", "b", card.Id));
        using HttpResponseMessage import = await stranger.ImportAsync(set.Id, append: false, ApiUser.Card("a", "b"));
        using HttpResponseMessage edit = await stranger.EditCardAsync(card.Id, isFrontSide: false, "b");
        int deleted = await stranger.DeleteSetAsync(set.Id);

        Assert.All(
            [read, export, save, import, edit],
            response => Assert.Equal(HttpStatusCode.NotFound, response.StatusCode));
        Assert.Equal(0, deleted);
        Assert.Empty(await stranger.GetSetsAsync());

        SetWithCardsDto unchanged = await owner.GetSetAsync(set.Id);
        Assert.Equal("Private", unchanged.Name);
        Assert.Equal([("owl", "сова")], Texts(unchanged.Cards));
    }

    [Fact]
    public async Task Statistics_CountAnswersAndShowHardestCards()
    {
        using ApiUser user = await _app.SignInNewUserAsync();
        SetWithCardsDto set = await user.CreateSetAsync(
            "Animals", ApiUser.Card("owl", "сова"), ApiUser.Card("cat", "кот"), ApiUser.Card("dog", "собака"));
        await user.CreateSetAsync("Empty");

        await LearnAsync(user, set.Cards[0].Id);
        await AnswerAsync(user, set.Cards[1].Id, false);
        foreach (bool isKnown in new[] { false, true, false })
        {
            await AnswerAsync(user, set.Cards[2].Id, isKnown);
        }

        SetStatisticsDto[] statistics = await user.GetStatisticsAsync();

        SetStatisticsDto animals = Assert.Single(statistics, item => item.SetId == set.Id);
        Assert.Equal((3, 1, 7), (animals.TotalCards, animals.LearntCards, animals.TotalCardsShown));
        Assert.Equal(
            [("dog", 2, 3), ("cat", 1, 1)],
            animals.HardestCards.Select(card => (card.Front, card.UnknownCount, card.ShownCount)));

        SetStatisticsDto empty = Assert.Single(statistics, item => item.SetName == "Empty");
        Assert.Equal((0, 0, 0), (empty.TotalCards, empty.LearntCards, empty.TotalCardsShown));
        Assert.Empty(empty.HardestCards);
    }

    private static IEnumerable<(string Front, string Back)> Texts(CardDto[] cards)
    {
        return cards.Select(card => (card.Front, card.Back));
    }

    // A card is learnt when it has at least three more right answers than wrong ones.
    private static async Task LearnAsync(ApiUser user, string cardId)
    {
        for (int i = 0; i < 3; i++)
        {
            await AnswerAsync(user, cardId, true);
        }
    }

    private static async Task AnswerAsync(ApiUser user, string cardId, bool isKnown)
    {
        using HttpResponseMessage response = await user.AnswerAsync(cardId, isKnown);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }
}
