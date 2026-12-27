namespace KramarDev.FlashcardTrainer.IBIZ.Core;

public interface IAppStateService
{
    // Everything the application needs right after sign-in.
    Task<AppStateDto> GetStateAsync(string userName, CT cancellationToken);
}
