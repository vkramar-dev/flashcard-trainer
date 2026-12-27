using System;
using System.Collections.Generic;
using System.Text;

namespace KramarDev.FlashcardTrainer.IDAL.Learning;

public interface ILearningUnitOfWork : IDisposable, IAsyncDisposable
{
    IAccountRepository Accounts { get; }

    ISettingsRepository Settings { get; }

    ISetsRepository Sets { get; }

    ICardsRepository Cards { get; }

    ILockRepository Locks { get; }

    // Prepares the storage. Call once at startup, before accepting requests.
    Task InitializeAsync(CT cancellationToken);

    Task BeginTransactionAsync(CT cancellationToken);

    Task CommitAsync(CT cancellationToken);

    Task RollbackAsync(CT cancellationToken);
}
