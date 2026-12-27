namespace KramarDev.FlashcardTrainer.IDAL.Learning;

public interface ILockRepository
{
    // Makes the changes of one account run one after another. Without it, two parallel changes of different
    // sets could read the same number of used characters, both pass the limit check and exceed the limit
    // together: each transaction sees its own snapshot, and writes to different documents do not conflict.
    // The check for unique front sides relies on this lock too.
    //
    // Requires an open transaction. Call it first, so that a conflict does not waste other work.
    // MongoDB does not wait for a lock: of two transactions that lock the same account, one gets
    // TransactionConflictException, and the caller repeats it from the start.
    Task LockAccountAsync(string userName, CT cancellationToken);
}
