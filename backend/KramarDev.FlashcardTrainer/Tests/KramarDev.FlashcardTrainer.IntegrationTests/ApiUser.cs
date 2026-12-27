using System.Net.Http.Json;
using KramarDev.FlashcardTrainer.IBIZ.Core.Dto;
using KramarDev.FlashcardTrainer.WebApi.Models;

namespace KramarDev.FlashcardTrainer.IntegrationTests;

// A signed-in user who works with the application only through its API.
public sealed class ApiUser : IDisposable
{
    private readonly HttpClient _client;

    public ApiUser(string email, HttpClient client)
    {
        Email = email;
        _client = client;
    }

    public string Email { get; }

    public static CardModel Card(string front, string back, string id = null)
    {
        return new CardModel { Id = id, Front = front, Back = back };
    }

    // Requests that may fail return the response, the others fail the test by themselves.

    public Task<HttpResponseMessage> GetAsync(string path)
    {
        return _client.GetAsync(path);
    }

    public Task<HttpResponseMessage> PostAsync(string path, object body)
    {
        return _client.PostAsJsonAsync(path, body);
    }

    public Task<HttpResponseMessage> PutAsync(string path)
    {
        return _client.PutAsync(path, null);
    }

    public Task<HttpResponseMessage> SaveSetAsync(string setId, string name, params CardModel[] cards)
    {
        return PostAsync("api/sets/create-or-update", new SetWithCardsModel { Id = setId, Name = name, Cards = cards });
    }

    public Task<HttpResponseMessage> ImportAsync(string setId, bool append, params CardModel[] cards)
    {
        return PostAsync($"api/sets/{setId}/import", new ImportModel { Append = append, Cards = cards });
    }

    public Task<HttpResponseMessage> EditCardAsync(string cardId, bool isFrontSide, string text)
    {
        return _client.PatchAsJsonAsync(
            $"api/sets/cards/{cardId}", new UpdateCardSideModel { IsFrontSide = isFrontSide, Text = text });
    }

    public Task<HttpResponseMessage> StartAsync(string setId)
    {
        return PostAsync("api/training/start", new StartModel { SetId = setId });
    }

    public Task<HttpResponseMessage> AnswerAsync(string cardId, bool isKnown)
    {
        return PostAsync("api/training/answer", new AnswerModel { CardId = cardId, IsKnown = isKnown });
    }

    public Task<HttpResponseMessage> DeleteAccountAsync()
    {
        return _client.DeleteAsync("api/auth/me");
    }

    public async Task<int> DeleteSetAsync(string setId)
    {
        using HttpResponseMessage response = await _client.DeleteAsync($"api/sets/{setId}");
        return await ReadAsync<int>(response);
    }

    public async Task<SetWithCardsDto> CreateSetAsync(string name, params CardModel[] cards)
    {
        using HttpResponseMessage response = await SaveSetAsync(null, name, cards);
        FullSetDto created = await ReadAsync<FullSetDto>(response);
        return await GetSetAsync(created.Id);
    }

    public Task<SetWithCardsDto> GetSetAsync(string setId)
    {
        return GetAsync<SetWithCardsDto>($"api/sets/set-with-cards?setId={setId}");
    }

    public Task<FullSetDto[]> GetSetsAsync()
    {
        return GetAsync<FullSetDto[]>("api/sets/sets");
    }

    public Task<SetStatisticsDto[]> GetStatisticsAsync()
    {
        return GetAsync<SetStatisticsDto[]>("api/statistics/statistics");
    }

    public async Task<long> GetUsedCharactersAsync()
    {
        return (await GetAsync<StorageUsageDto>("api/app/storage")).UsedCharacters;
    }

    public async Task<T> GetAsync<T>(string path)
    {
        using HttpResponseMessage response = await GetAsync(path);
        return await ReadAsync<T>(response);
    }

    public static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>();
    }

    public void Dispose()
    {
        _client.Dispose();
    }
}
