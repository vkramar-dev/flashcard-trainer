using KramarDev.FlashcardTrainer.BIZ.Core;
using KramarDev.FlashcardTrainer.IBIZ.Core.Dto;
using KramarDev.FlashcardTrainer.IDAL.Learning.Dto;

namespace KramarDev.FlashcardTrainer.UnitTests;

public sealed class AppStateServiceTests : IDisposable
{
    private const string UserName = "learner@example.test";

    private readonly FakeStatisticsUnitOfWork _sets = new();
    private readonly FakeSettingsUnitOfWork _settings = new();
    private readonly AppStateService _service;

    public AppStateServiceTests()
    {
        _service = new AppStateService(new SetsService(_sets), new SettingsService(_settings));
    }

    [Fact]
    public async Task GetState_NewUser_ReturnsNoSetsAndDefaultSettings()
    {
        AppStateDto state = await _service.GetStateAsync(UserName, CancellationToken.None);

        Assert.Equal(UserName, state.UserName);
        // The frontend reads the length without a null check.
        Assert.NotNull(state.Sets);
        Assert.Empty(state.Sets);
        Assert.Equal("graphite", state.Settings.ColorScheme);
        Assert.Equal(0, state.Storage.UsedCharacters);
        Assert.Equal(1_000_000, state.Storage.CharacterLimit);
    }

    [Fact]
    public async Task GetState_ReturnsSetsSettingsAndCharactersOfAllSets()
    {
        _sets.AllSets =
        [
            new SetDto { Id = "a", SetName = "Animals", UsedCharacters = 700 },
            new SetDto { Id = "b", SetName = "Birds", UsedCharacters = 50 }
        ];
        _settings.Rows[UserName] = new UserSettingsDto
        {
            ColorScheme = "coastal",
            HideKnownCards = false,
            MaxCardsPerTrainingSession = 7
        };

        AppStateDto state = await _service.GetStateAsync(UserName, CancellationToken.None);

        Assert.Equal(["Animals", "Birds"], state.Sets.Select(set => set.Name));
        Assert.Equal("coastal", state.Settings.ColorScheme);
        Assert.False(state.Settings.HideKnownCards);
        Assert.Equal(7, state.Settings.MaxCardsPerTrainingSession);
        Assert.Equal(750, state.Storage.UsedCharacters);
    }

    public void Dispose()
    {
        _sets.Dispose();
        _settings.Dispose();
    }
}
