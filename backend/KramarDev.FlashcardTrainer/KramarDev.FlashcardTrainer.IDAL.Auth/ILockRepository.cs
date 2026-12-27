namespace KramarDev.FlashcardTrainer.IDAL.Auth;

public interface ILockRepository
{
    // Requires an active transaction and is released when that transaction ends.
    Task<bool> TryAcquireLockAsync(string resource, CT cancellationToken);
}
