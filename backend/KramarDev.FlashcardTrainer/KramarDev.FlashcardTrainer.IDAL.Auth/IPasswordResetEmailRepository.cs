using KramarDev.FlashcardTrainer.IDAL.Auth.Dto;

namespace KramarDev.FlashcardTrainer.IDAL.Auth;

public interface IPasswordResetEmailRepository
{
    Task<int> CountSinceAsync(DateTime sinceUtc, CT cancellationToken);

    Task<int> CountByEmailHashSinceAsync(string emailHash, DateTime sinceUtc, CT cancellationToken);

    Task<int> CountByIpAddressSinceAsync(string ipAddress, DateTime sinceUtc, CT cancellationToken);

    // The change is written by IAuthUnitOfWork.SaveChangesAsync.
    void Add(PasswordResetEmailDto email);

    // Executes immediately, without IAuthUnitOfWork.SaveChangesAsync.
    Task DeleteSentBeforeAsync(DateTime cutoffUtc, CT cancellationToken);
}
