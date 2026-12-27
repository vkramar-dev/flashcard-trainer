using System.Net;
using KramarDev.FlashcardTrainer.IBIZ.Core.Dto;
using KramarDev.FlashcardTrainer.IDAL.Learning;
using KramarDev.FlashcardTrainer.IDAL.Learning.Dto;
using KramarDev.FlashcardTrainer.WebApi.Models;
using Microsoft.Extensions.DependencyInjection;

namespace KramarDev.FlashcardTrainer.IntegrationTests;

public sealed class TrainingTests
{
    private readonly TestApp _app;

    public TrainingTests(TestApp app)
    {
        _app = app;
    }

    [Fact]
    public async Task Start_ReturnsDifferentCardsOfTheSetUpToTheLimit()
    {
        using ApiUser user = await _app.SignInNewUserAsync();
        SetWithCardsDto set = await user.CreateSetAsync("Multiplication", CreateCards(120));

        CardDto[] cards = await StartAsync(user, set.Id);

        Assert.Equal(20, cards.Length);
        Assert.Equal(20, cards.Select(card => card.Id).Distinct().Count());
        Assert.All(cards, card => Assert.Contains(set.Cards, saved =>
            saved.Id == card.Id && saved.Front == card.Front && saved.Back == card.Back));
    }

    [Theory]
    [InlineData("0123456789abcdef01234567")]
    [InlineData("not-an-id")]
    public async Task Start_UnknownSet_ReturnsNotFound(string setId)
    {
        using ApiUser user = await _app.SignInNewUserAsync();

        using HttpResponseMessage response = await user.StartAsync(setId);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task StartAndAnswer_SetOfAnotherUser_ReturnNotFound()
    {
        using ApiUser owner = await _app.SignInNewUserAsync();
        using ApiUser stranger = await _app.SignInNewUserAsync();
        SetWithCardsDto set = await owner.CreateSetAsync("Private", CreateCards(1));

        using HttpResponseMessage start = await stranger.StartAsync(set.Id);
        using HttpResponseMessage answer = await stranger.AnswerAsync(set.Cards[0].Id, true);

        Assert.Equal(HttpStatusCode.NotFound, start.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, answer.StatusCode);
        await AssertProgressAsync(owner, set.Id, know: 0, notKnow: 0, isLearnt: false);
    }

    [Fact]
    public async Task Answer_EveryCardOfTheRound_IsCounted()
    {
        using ApiUser user = await _app.SignInNewUserAsync();
        SetWithCardsDto set = await user.CreateSetAsync("Multiplication", CreateCards(120));

        foreach (CardDto card in await StartAsync(user, set.Id))
        {
            await AnswerAsync(user, card.Id, true);
        }

        SetStatisticsDto statistics = Assert.Single(await user.GetStatisticsAsync());
        Assert.Equal(20, statistics.TotalCardsShown);
    }

    [Fact]
    public async Task Answer_SavesCountersAndLearntStatus()
    {
        using ApiUser user = await _app.SignInNewUserAsync();
        SetWithCardsDto set = await user.CreateSetAsync("Counters", CreateCards(1));
        await AssertProgressAsync(user, set.Id, know: 0, notKnow: 0, isLearnt: false);

        // When one of the counters reaches eight, both are divided by four.
        (bool IsKnown, int Know, int NotKnow, bool IsLearnt)[] steps =
        [
            (true, 1, 0, false),
            (true, 2, 0, false),
            (true, 3, 0, true),
            (true, 4, 0, true),
            (false, 4, 1, true),
            (false, 4, 2, false),
            (false, 4, 3, false),
            (false, 4, 4, false),
            (true, 5, 4, false),
            (true, 6, 4, false),
            (true, 7, 4, true),
            (false, 7, 5, false),
            (true, 4, 1, true)
        ];

        foreach ((bool isKnown, int know, int notKnow, bool isLearnt) in steps)
        {
            await AnswerAsync(user, set.Cards[0].Id, isKnown);
            await AssertProgressAsync(user, set.Id, know, notKnow, isLearnt);
        }
    }

    private static CardModel[] CreateCards(int count)
    {
        return Enumerable.Range(1, count).Select(i => ApiUser.Card($"{i} * 2", $"{i * 2}")).ToArray();
    }

    private static async Task<CardDto[]> StartAsync(ApiUser user, string setId)
    {
        using HttpResponseMessage response = await user.StartAsync(setId);
        return await ApiUser.ReadAsync<CardDto[]>(response);
    }

    private static async Task AnswerAsync(ApiUser user, string cardId, bool isKnown)
    {
        using HttpResponseMessage response = await user.AnswerAsync(cardId, isKnown);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    // The API does not return the counters of a card, so they are read from the database.
    private async Task AssertProgressAsync(ApiUser user, string setId, int know, int notKnow, bool isLearnt)
    {
        await using AsyncServiceScope scope = _app.Services.CreateAsyncScope();
        ILearningUnitOfWork unitOfWork = scope.ServiceProvider.GetRequiredService<ILearningUnitOfWork>();
        LearningCardDto card = Assert.Single(
            await unitOfWork.Cards.GetBySetAsync(user.Email, setId, CancellationToken.None));

        Assert.Equal((know, notKnow, isLearnt), (card.KnowCounter, card.NotKnowCounter, card.IsLearnt));

        FullSetDto set = Assert.Single(await user.GetSetsAsync());
        Assert.Equal(isLearnt ? 1 : 0, set.LearntCards);
    }
}
