using System.ComponentModel.DataAnnotations;
using KramarDev.FlashcardTrainer.BIZ.Core;
using KramarDev.FlashcardTrainer.IBIZ.Core.Dto;
using KramarDev.FlashcardTrainer.IDAL.Learning.Dto;

namespace KramarDev.FlashcardTrainer.UnitTests;

public sealed class SettingsServiceTests : IDisposable
{
    private const string UserName = "learner@example.test";

    private readonly FakeSettingsUnitOfWork _unitOfWork = new();
    private readonly SettingsService _service;

    public SettingsServiceTests()
    {
        _service = new SettingsService(_unitOfWork);
    }

    [Fact]
    public async Task GetSettings_WithoutRecord_ReturnsDefaultsAndSavesNothing()
    {
        await AssertSettingsAsync("graphite", hideKnownCards: true, maxCards: 20);

        Assert.Empty(_unitOfWork.Rows);
    }

    [Fact]
    public async Task FirstChange_CreatesRecordWithDefaultsForOtherValues()
    {
        await _service.SetHideKnownCardsAsync(UserName, false, CancellationToken.None);

        Assert.Single(_unitOfWork.Rows);
        await AssertSettingsAsync("graphite", hideKnownCards: false, maxCards: 20);
    }

    [Fact]
    public async Task EachChange_KeepsOtherValues()
    {
        await _service.SetColorSchemeAsync(UserName, "coastal", CancellationToken.None);
        await _service.SetMaxCardsPerTrainingSessionAsync(UserName, 7, CancellationToken.None);
        await _service.SetHideKnownCardsAsync(UserName, false, CancellationToken.None);

        await AssertSettingsAsync("coastal", hideKnownCards: false, maxCards: 7);
    }

    [Fact]
    public async Task FirstChange_KeepsRecordCreatedByAnotherRequest()
    {
        _unitOfWork.CreatedByAnotherRequest = new UserSettingsDto
        {
            ColorScheme = "forest",
            HideKnownCards = false,
            MaxCardsPerTrainingSession = 50
        };

        await _service.SetColorSchemeAsync(UserName, "mist", CancellationToken.None);

        await AssertSettingsAsync("mist", hideKnownCards: false, maxCards: 50);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("neon")]
    [InlineData("Graphite")]
    public async Task SetColorScheme_RejectsUnsupportedValue(string scheme)
    {
        await Assert.ThrowsAsync<ValidationException>(
            () => _service.SetColorSchemeAsync(UserName, scheme, CancellationToken.None));

        Assert.Empty(_unitOfWork.Rows);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    [InlineData(100)]
    public async Task SetMaxCards_AcceptsZeroAndFourOrMore(int maxCards)
    {
        await _service.SetMaxCardsPerTrainingSessionAsync(UserName, maxCards, CancellationToken.None);

        await AssertSettingsAsync("graphite", hideKnownCards: true, maxCards);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task SetMaxCards_RejectsOtherValues(int maxCards)
    {
        await Assert.ThrowsAsync<ValidationException>(
            () => _service.SetMaxCardsPerTrainingSessionAsync(UserName, maxCards, CancellationToken.None));

        Assert.Empty(_unitOfWork.Rows);
    }

    public void Dispose()
    {
        _unitOfWork.Dispose();
    }

    private async Task AssertSettingsAsync(string colorScheme, bool hideKnownCards, int maxCards)
    {
        SettingsDto settings = await _service.GetSettingsAsync(UserName, CancellationToken.None);

        Assert.Equal(colorScheme, settings.ColorScheme);
        Assert.Equal(hideKnownCards, settings.HideKnownCards);
        Assert.Equal(maxCards, settings.MaxCardsPerTrainingSession);
    }
}
