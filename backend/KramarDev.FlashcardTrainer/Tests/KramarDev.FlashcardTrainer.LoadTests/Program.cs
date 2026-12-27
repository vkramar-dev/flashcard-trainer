using System.Collections.Concurrent;
using System.Net.Http.Json;
using System.Text.Json;
using KramarDev.FlashcardTrainer.TestDataGenerator;
using LoadTestEngine;

await DataGenerator.ClearAllTestUsersAndTheirDataAsync();

const int partialAnswers = 7;
const string apiRoot = "https://localhost:7291/api/";
const string tokenCookie = "__Host-fc-token";

var jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);
using var api = CreateApiClient();
var sessions = new ConcurrentDictionary<string, TrainingSession>();

try
{
    GeneratedUser[] users = await DataGenerator.GenerateUsersWithSetsAndCardsAsync(200, 1, 120);
    string[] userTokens = users.Select(x => x.Token).ToArray();
    TestScenario<string>[] scenarios = [CreateScenario_1(), CreateScenario_2(), CreateScenario_3()];
    var result = await LoadTestRunner.RunSteppedLoadAsync(userTokens, 20, 200, 10, scenarios);
}
finally
{
    Console.WriteLine($"Cleaned: {await DataGenerator.ClearAllTestUsersAndTheirDataAsync()}");
}

try
{
    GeneratedUser[] users = await DataGenerator.GenerateUsersWithSetsAndCardsAsync(800, 1, 120);
    string[] userTokens = users.Select(x => x.Token).ToArray();
    TestScenario<string>[] scenarios = [CreateScenario_1(), CreateScenario_2(), CreateScenario_3()];
    var result = await LoadTestRunner.RunLoadAsync<string>(userTokens, 30, 120, scenarios);
}
finally
{
    Console.WriteLine($"Cleaned: {await DataGenerator.ClearAllTestUsersAndTheirDataAsync()}");
}

TestScenario<string> CreateScenario_1()
{
    return new TestScenario<string>("scenario 1", 1, async (token) =>
    {
        TrainingCard[] cards = await StartTrainingAsync(token);
        await AnswerAsync(token, cards, cards.Length);
        await LookAtStatisticsAsync(token);
    });
}

TestScenario<string> CreateScenario_2()
{
    return new TestScenario<string>("scenario 2", 1, async (token) =>
    {
        TrainingCard[] cards = await StartTrainingAsync(token);
        await AnswerAsync(token, cards, partialAnswers);
    });
}

TestScenario<string> CreateScenario_3()
{
    return new TestScenario<string>("scenario 3", 1, async (token) =>
    {
        TrainingCard[] cards = await StartTrainingAsync(token);
        await AnswerAsync(token, cards, cards.Length);
        await OpenSettingsAsync(token);
    });
}

async Task<TrainingCard[]> StartTrainingAsync(string token)
{
    TrainingSession session = await SessionAsync(token);
    TrainingCard[] cards = await MeasuredCall.RunAsync(
        "POST /api/training/start",
        () => ReadAsync<TrainingCard[]>(
            token,
            HttpMethod.Post,
            "training/start",
            new StartBody(session.SetId, session.HideKnownCards)));

    if (cards == null || cards.Length == 0 || cards.Any(card => string.IsNullOrEmpty(card.Id)))
        throw new InvalidOperationException("Training start returned no cards.");

    return cards;
}

async Task AnswerAsync(string token, TrainingCard[] cards, int answerCount)
{
    if (answerCount > cards.Length)
    {
        throw new InvalidOperationException(
            $"Training returned {cards.Length} cards, which is fewer than the {answerCount} answers this scenario makes.");
    }

    for (int index = 0; index < answerCount; index++)
    {
        string cardId = cards[index].Id;
        // The two training buttons. Most answers are "don't know", as in a new set.
        bool isKnown = Random.Shared.Next(100) < 40;
        await MeasuredCall.RunAsync(
            "POST /api/training/answer",
            () => PostAsync(token, "training/answer", new AnswerBody(cardId, isKnown)));
    }
}

async Task LookAtStatisticsAsync(string token)
{
    TrainingSession session = await SessionAsync(token);
    SetStatistics[] statistics = await MeasuredCall.RunAsync(
        "GET /api/statistics/statistics",
        () => ReadAsync<SetStatistics[]>(token, HttpMethod.Get, "statistics/statistics", null));

    if (statistics == null || !statistics.Any(set => set.SetId == session.SetId))
        throw new InvalidOperationException("Statistics did not include the trained set.");
}

async Task OpenSettingsAsync(string token)
{
    // The settings page renders the account state already loaded for the signed-in user.
    AppState state = await MeasuredCall.RunAsync(
        "GET /api/app/state",
        () => ReadAsync<AppState>(token, HttpMethod.Get, "app/state", null));

    if (string.IsNullOrWhiteSpace(state?.Settings?.ColorScheme))
        throw new InvalidOperationException("Settings did not include a color scheme.");
}

async Task<TrainingSession> SessionAsync(string token)
{
    if (sessions.TryGetValue(token, out TrainingSession existing))
        return existing;

    AppState state = await MeasuredCall.RunAsync(
        "GET /api/app/state",
        () => ReadAsync<AppState>(token, HttpMethod.Get, "app/state", null));

    SetItem set = state?.Sets?.FirstOrDefault()
        ?? throw new InvalidOperationException("The account has no set to train.");
    if (state.Settings == null)
        throw new InvalidOperationException("The account has no settings.");

    var session = new TrainingSession(set.Id, state.Settings.HideKnownCards);
    return sessions.GetOrAdd(token, session);
}

async Task<T> ReadAsync<T>(string token, HttpMethod method, string path, object body)
{
    using HttpResponseMessage response = await SendRequestAsync(token, method, path, body);
    if (!response.IsSuccessStatusCode)
        await ThrowForStatusAsync(path, response);

    T payload = await response.Content.ReadFromJsonAsync<T>(jsonOptions);
    if (payload == null)
        throw new InvalidOperationException(path + " returned an empty body.");

    return payload;
}

async Task PostAsync(string token, string path, object body)
{
    using HttpResponseMessage response = await SendRequestAsync(token, HttpMethod.Post, path, body);
    if (!response.IsSuccessStatusCode)
        await ThrowForStatusAsync(path, response);
}

async Task<HttpResponseMessage> SendRequestAsync(string token, HttpMethod method, string path, object body)
{
    using var request = new HttpRequestMessage(method, path);
    request.Headers.Add("Cookie", $"{tokenCookie}={token}");
    if (body != null)
        request.Content = JsonContent.Create(body, options: jsonOptions);

    return await api.SendAsync(request);
}

static async Task ThrowForStatusAsync(string path, HttpResponseMessage response)
{
    string body = await response.Content.ReadAsStringAsync();
    if (body.Length > 500)
        body = body[..500];

    throw new HttpRequestException(path + " failed with HTTP " + (int)response.StatusCode + ". " + body);
}

static HttpClient CreateApiClient()
{
    var handler = new SocketsHttpHandler
    {
        PooledConnectionLifetime = TimeSpan.FromMinutes(10),
        MaxConnectionsPerServer = int.MaxValue,
        // All users share this client, so every request brings its own cookie.
        UseCookies = false
    };

    return new HttpClient(handler, disposeHandler: true)
    {
        BaseAddress = new Uri(apiRoot),
        Timeout = TimeSpan.FromSeconds(30)
    };
}

internal sealed record TrainingSession(string SetId, bool HideKnownCards);

internal sealed record StartBody(string SetId, bool ShouldHide);

internal sealed record AnswerBody(string CardId, bool IsKnown);

internal sealed class TrainingCard
{
    public string Id { get; set; }
}

internal sealed class AppState
{
    public SetItem[] Sets { get; set; }

    public SettingsItem Settings { get; set; }
}

internal sealed class SetItem
{
    public string Id { get; set; }
}

internal sealed class SettingsItem
{
    public string ColorScheme { get; set; }

    public bool HideKnownCards { get; set; }
}

internal sealed class SetStatistics
{
    public string SetId { get; set; }
}
