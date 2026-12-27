namespace KramarDev.FlashcardTrainer.IDAL.Learning;

public interface IAccountRepository
{
    // Deletes everything the account has in this database.
    Task DeleteAsync(string userName, CT cancellationToken);
}
