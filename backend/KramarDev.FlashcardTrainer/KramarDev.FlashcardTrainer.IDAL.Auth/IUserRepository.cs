using KramarDev.FlashcardTrainer.IDAL.Auth.Dto;

namespace KramarDev.FlashcardTrainer.IDAL.Auth;

public interface IUserRepository
{
    // Every registration attempt is recorded after its verification email is sent.
    Task<int> CountRegistrationEmailsSinceAsync(DateTime sinceUtc, CT cancellationToken);

    Task<int> CountRegistrationEmailsByIpAddressSinceAsync(
        string ipAddress,
        DateTime sinceUtc,
        CT cancellationToken);

    // Requires an active transaction: the row stays locked until that transaction ends.
    Task<RegistrationAttemptDto> LockNewestRegistrationAttemptAsync(
        string normalizedEmail,
        CT cancellationToken);

    // The change is written by IAuthUnitOfWork.SaveChangesAsync.
    void AddRegistrationAttempt(RegistrationAttemptDto attempt);

    // Updates FailCount and IsCompleted. The change is written by IAuthUnitOfWork.SaveChangesAsync.
    Task UpdateRegistrationAttemptAsync(RegistrationAttemptDto attempt, CT cancellationToken);

    Task<bool> IsIpAddressBlockedAsync(string ipAddress, DateTime nowUtc, CT cancellationToken);

    // The change is written by IAuthUnitOfWork.SaveChangesAsync.
    void BlockIpAddress(string ipAddress, DateTime expiresAtUtc);

    // These two execute immediately, without IAuthUnitOfWork.SaveChangesAsync.
    Task DeleteRegistrationAttemptsBeforeAsync(DateTime cutoffUtc, CT cancellationToken);

    Task DeleteExpiredIpAddressBlocksAsync(DateTime nowUtc, CT cancellationToken);
}
