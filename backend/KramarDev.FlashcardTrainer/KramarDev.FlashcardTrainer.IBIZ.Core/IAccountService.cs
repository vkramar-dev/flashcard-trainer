namespace KramarDev.FlashcardTrainer.IBIZ.Core;

public interface IAccountService
{
    // Deletes the account with all its sets, cards and settings, and ends its sessions on all devices.
    Task DeleteAsync(string userName, CT cancellationToken);
}
