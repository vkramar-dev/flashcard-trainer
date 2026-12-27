using System.Net;
using KramarDev.FlashcardTrainer.IBIZ.Core.Dto;

namespace KramarDev.FlashcardTrainer.IntegrationTests;

public sealed class SettingsTests
{
    private readonly TestApp _app;

    public SettingsTests(TestApp app)
    {
        _app = app;
    }

    [Fact]
    public async Task ColorScheme_SavesSupportedValueAndRejectsOthers()
    {
        using ApiUser user = await _app.SignInNewUserAsync();
        Assert.Equal("graphite", (await GetSettingsAsync(user)).ColorScheme);

        using HttpResponseMessage accepted = await user.PutAsync("api/settings/scheme?scheme=coastal");
        Assert.Equal(HttpStatusCode.NoContent, accepted.StatusCode);

        using HttpResponseMessage rejected = await user.PutAsync("api/settings/scheme?scheme=neon");
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        Assert.Equal("coastal", (await GetSettingsAsync(user)).ColorScheme);
    }

    [Fact]
    public async Task MaxCards_SavesZeroAndFourAndRejectsLessThanFour()
    {
        using ApiUser user = await _app.SignInNewUserAsync();

        foreach (int valid in new[] { 0, 4 })
        {
            using HttpResponseMessage accepted = await PutMaxCardsAsync(user, valid);
            Assert.Equal(HttpStatusCode.NoContent, accepted.StatusCode);
            Assert.Equal(valid, (await GetSettingsAsync(user)).MaxCardsPerTrainingSession);
        }

        foreach (int invalid in new[] { -1, 1, 2, 3 })
        {
            using HttpResponseMessage rejected = await PutMaxCardsAsync(user, invalid);
            Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
            Assert.Equal(4, (await GetSettingsAsync(user)).MaxCardsPerTrainingSession);
        }
    }

    private static Task<HttpResponseMessage> PutMaxCardsAsync(ApiUser user, int maxCards)
    {
        return user.PutAsync(
            $"api/settings/max-cards-per-training-session?maxCardsPerTrainingSession={maxCards}");
    }

    private static async Task<SettingsDto> GetSettingsAsync(ApiUser user)
    {
        return (await user.GetAsync<AppStateDto>("api/app/state")).Settings;
    }
}
