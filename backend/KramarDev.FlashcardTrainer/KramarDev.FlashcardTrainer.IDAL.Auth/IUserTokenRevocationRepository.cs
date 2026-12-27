using KramarDev.FlashcardTrainer.IDAL.Auth.Dto;

namespace KramarDev.FlashcardTrainer.IDAL.Auth;

public interface IUserTokenRevocationRepository
{
    Task<UserTokenRevocationDto[]> GetAllAsync(CT cancellationToken);

    Task<DateTime?> GetRevokedAtUtcAsync(string userId, CT cancellationToken);

    // The change is written by IAuthUnitOfWork.SaveChangesAsync.
    Task SetRevokedAtUtcAsync(string userId, DateTime revokedAtUtc, CT cancellationToken);

    // Executes immediately, without IAuthUnitOfWork.SaveChangesAsync.
    Task DeleteRevokedBeforeAsync(DateTime cutoffUtc, CT cancellationToken);
}
