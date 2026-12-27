using System.Data;
using Microsoft.AspNetCore.Identity;

namespace KramarDev.FlashcardTrainer.IDAL.Auth;

public interface IAuthUnitOfWork : IDisposable, IAsyncDisposable
{
    // For UserManager only, whose changes join the transaction of this unit of work.
    IUserStore<IdentityUser> UserStore { get; }

    IUserRepository Users { get; }

    IUserTokenRevocationRepository TokenRevocations { get; }

    IPasswordResetEmailRepository PasswordResetEmails { get; }

    ILockRepository Locks { get; }

    // Prepares the storage. Call once at startup, before accepting requests.
    Task InitializeAsync(CT cancellationToken);

    Task BeginTransactionAsync(CT cancellationToken);

    Task BeginTransactionAsync(IsolationLevel isolationLevel, CT cancellationToken);

    Task CommitAsync(CT cancellationToken);

    // Does nothing after a commit, so it can always be called in a finally block.
    Task RollbackAsync(CT cancellationToken);

    Task SaveChangesAsync(CT cancellationToken);
}
