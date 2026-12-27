namespace KramarDev.FlashcardTrainer.IDAL.Learning;

public interface ISettingsRepository
{
    Task<UserSettingsDto> GetAsync(
        string userName, CT cancellationToken);

    Task<bool> CreateIfMissingAsync(
        string userName, UserSettingsDto settings, CT cancellationToken);

    Task<bool> SetColorSchemeAsync(
        string userName, string colorScheme, CT cancellationToken);

    Task<bool> SetHideKnownCardsAsync(
        string userName, bool hideKnownCards, CT cancellationToken);

    Task<bool> SetMaxCardsPerTrainingSessionAsync(
        string userName, int maxCardsPerTrainingSession, CT cancellationToken);
}
