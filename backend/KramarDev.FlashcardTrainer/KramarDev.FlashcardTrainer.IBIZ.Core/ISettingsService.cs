namespace KramarDev.FlashcardTrainer.IBIZ.Core;

public interface ISettingsService
{
    Task<SettingsDto> GetSettingsAsync(string userName, CT cancellationToken);

    Task SetColorSchemeAsync(string userName, string schemeName, CT cancellationToken);

    Task SetMaxCardsPerTrainingSessionAsync(string userName, int maxCardsPerTrainingSession, CT cancellationToken);

    Task SetHideKnownCardsAsync(string userName, bool hideKnownCards, CT cancellationToken);
}
