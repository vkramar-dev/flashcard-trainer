using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using KramarDev.FlashcardTrainer.IBIZ.Core;
using KramarDev.FlashcardTrainer.IBIZ.Core.Dto;
using KramarDev.FlashcardTrainer.WebApi.Models;

namespace KramarDev.FlashcardTrainer.IntegrationTests;

// The frontend translates errors by these codes and values.
public sealed class ErrorCodesTests
{
    private const string UnknownId = "0123456789abcdef01234567";

    private readonly TestApp _app;

    public ErrorCodesTests(TestApp app)
    {
        _app = app;
    }

    [Fact]
    public async Task RepeatedFront_ReturnsCodeAndFront()
    {
        using ApiUser user = await _app.SignInNewUserAsync();

        using HttpResponseMessage response = await user.SaveSetAsync(
            null, "Animals", ApiUser.Card("owl", "сова"), ApiUser.Card("OWL", "филин"));

        JsonElement error = await ReadErrorAsync(response, HttpStatusCode.Conflict, LearningErrorCodes.DuplicateFront);
        Assert.Equal("OWL", error.GetProperty("front").GetString());
    }

    [Fact]
    public async Task TooManyCharacters_ReturnsCodeAndNumbers()
    {
        using ApiUser user = await _app.SignInNewUserAsync();

        // 2001 cards of 500 characters.
        string back = new string('x', 494);
        CardModel[] cards = Enumerable.Range(0, 2001).Select(i => ApiUser.Card($"{i:D6}", back)).ToArray();
        using HttpResponseMessage response = await user.SaveSetAsync(null, "Big", cards);

        JsonElement error = await ReadErrorAsync(
            response, HttpStatusCode.BadRequest, LearningErrorCodes.AccountLimitReached);
        Assert.Equal(1_000_000, error.GetProperty("limit").GetInt64());
        Assert.Equal(1_000_500, error.GetProperty("used").GetInt64());
    }

    [Fact]
    public async Task MissingData_ReturnsCode()
    {
        using ApiUser user = await _app.SignInNewUserAsync();
        SetWithCardsDto empty = await user.CreateSetAsync("Empty");

        using HttpResponseMessage import = await user.ImportAsync(UnknownId, append: true, ApiUser.Card("a", "b"));
        using HttpResponseMessage edit = await user.EditCardAsync(UnknownId, isFrontSide: true, "a");
        using HttpResponseMessage start = await user.StartAsync(empty.Id);

        await ReadErrorAsync(import, HttpStatusCode.NotFound, LearningErrorCodes.SetNotFound);
        await ReadErrorAsync(edit, HttpStatusCode.NotFound, LearningErrorCodes.CardNotFound);
        await ReadErrorAsync(start, HttpStatusCode.NotFound, LearningErrorCodes.NoCards);
    }

    private static async Task<JsonElement> ReadErrorAsync(
        HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);

        JsonElement error = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(code, error.GetProperty("code").GetString());
        return error;
    }
}
