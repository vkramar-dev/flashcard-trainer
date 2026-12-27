using System.Net;
using KramarDev.FlashcardTrainer.IBIZ.Core.Dto;
using KramarDev.FlashcardTrainer.WebApi.Models;

namespace KramarDev.FlashcardTrainer.IntegrationTests;

// What one user does at the same time, for example in two browser tabs.
public sealed class ParallelChangesTests
{
    private const int Changes = 5;

    private readonly TestApp _app;

    public ParallelChangesTests(TestApp app)
    {
        _app = app;
    }

    // Each change goes to its own set, so only the account lock makes them wait for each other.
    [Theory]
    [InlineData("create")]
    [InlineData("update")]
    [InlineData("import")]
    [InlineData("edit card")]
    public async Task DifferentSets_CannotExceedAccountLimitTogether(string change)
    {
        const int added = 300;
        using ApiUser user = await _app.SignInNewUserAsync();
        SetWithCardsDto[] sets = new SetWithCardsDto[Changes];
        for (int i = 0; i < Changes; i++)
        {
            sets[i] = await user.CreateSetAsync($"Set {i}", ApiUser.Card("a", "b"));
        }

        // 999,500 of the allowed 1,000,000 characters: there is room for one change, but not for two.
        await user.CreateSetAsync("Filler", CreateCards(1999, backLength: 494));
        long usedBefore = await user.GetUsedCharactersAsync();
        string text = new string('x', added);

        HttpResponseMessage[] responses = await Task.WhenAll(sets.Select(set => change switch
        {
            "create" => user.SaveSetAsync(null, "New", ApiUser.Card("n", text[1..])),
            "update" => user.SaveSetAsync(set.Id, set.Name, ApiUser.Card("a", "b" + text, set.Cards[0].Id)),
            "import" => user.ImportAsync(set.Id, append: true, ApiUser.Card("n", text[1..])),
            "edit card" => user.EditCardAsync(set.Cards[0].Id, isFrontSide: false, "b" + text),
            _ => throw new ArgumentOutOfRangeException(nameof(change))
        }));

        AssertOneSucceeded(responses, HttpStatusCode.BadRequest);
        Assert.Equal(usedBefore + added, await user.GetUsedCharactersAsync());
    }

    [Theory]
    [InlineData("import")]
    [InlineData("edit card")]
    public async Task OneSet_CannotGetTheSameFrontTwice(string change)
    {
        using ApiUser user = await _app.SignInNewUserAsync();
        SetWithCardsDto set = await user.CreateSetAsync("Animals", CreateCards(Changes, backLength: 1));

        HttpResponseMessage[] responses = await Task.WhenAll(set.Cards.Select(card => change switch
        {
            "import" => user.ImportAsync(set.Id, append: true, ApiUser.Card("owl", "сова")),
            "edit card" => user.EditCardAsync(card.Id, isFrontSide: true, "owl"),
            _ => throw new ArgumentOutOfRangeException(nameof(change))
        }));

        AssertOneSucceeded(responses, HttpStatusCode.Conflict);
        Assert.Single((await user.GetSetAsync(set.Id)).Cards, card => card.Front == "owl");
    }

    [Fact]
    public async Task AnswersToOneCard_AreAllCounted()
    {
        using ApiUser user = await _app.SignInNewUserAsync();
        SetWithCardsDto set = await user.CreateSetAsync("Animals", ApiUser.Card("owl", "сова"));

        for (int i = 0; i < 5; i++)
        {
            await AnswerTogetherAsync(user, set.Cards[0].Id, set.Cards[0].Id);
        }

        Assert.Equal(10, Assert.Single(await user.GetStatisticsAsync()).TotalCardsShown);
    }

    [Fact]
    public async Task CardsLearntTogether_AreAllCountedInTheSet()
    {
        using ApiUser user = await _app.SignInNewUserAsync();
        SetWithCardsDto set = await user.CreateSetAsync("Animals", CreateCards(10, backLength: 1));

        foreach (CardDto[] pair in set.Cards.Chunk(2))
        {
            // The third right answer makes a card learnt.
            for (int i = 0; i < 3; i++)
            {
                await AnswerTogetherAsync(user, pair[0].Id, pair[1].Id);
            }
        }

        Assert.Equal(10, Assert.Single(await user.GetSetsAsync()).LearntCards);
    }

    private static async Task AnswerTogetherAsync(ApiUser user, params string[] cardIds)
    {
        HttpResponseMessage[] responses = await Task.WhenAll(cardIds.Select(id => user.AnswerAsync(id, true)));
        Assert.All(responses, response => Assert.Equal(HttpStatusCode.NoContent, response.StatusCode));
    }

    private static void AssertOneSucceeded(HttpResponseMessage[] responses, HttpStatusCode others)
    {
        HttpStatusCode[] expected = [HttpStatusCode.OK, .. Enumerable.Repeat(others, responses.Length - 1)];
        Assert.Equal(expected, responses.Select(response => response.StatusCode).Order());
    }

    // Every front has six characters.
    private static CardModel[] CreateCards(int count, int backLength)
    {
        string back = new string('x', backLength);
        return Enumerable.Range(0, count).Select(i => ApiUser.Card($"{i:D6}", back)).ToArray();
    }
}
