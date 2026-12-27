using KramarDev.FlashcardTrainer.IDAL.Learning;
using MongoDB.Driver;

namespace KramarDev.FlashcardTrainer.DAL.Learning.Database;

internal enum TransactionMode
{
    // Uses the open transaction, if there is one.
    Optional,

    // Uses the open transaction or starts its own, which the driver repeats after a conflict.
    JoinOrStart,

    // Fails without an open transaction.
    RequireActive
}

// One instance per unit of work. Only the client and collection handles are shared across scopes.
internal sealed class LearningSession : IDisposable, IAsyncDisposable
{
    private static readonly TransactionOptions _options = new TransactionOptions(
        readConcern: ReadConcern.Snapshot,
        readPreference: ReadPreference.Primary,
        writeConcern: WriteConcern.WMajority);

    private readonly Lock _gate = new Lock();
    private IClientSessionHandle _transaction;
    private bool _requiresRollback;
    private bool _changingTransaction;
    private int _running;
    private bool _disposed;

    internal LearningSession(LearningDb database)
    {
        Database = database;
    }

    internal LearningDb Database { get; }

    internal async Task BeginTransactionAsync(CT cancellationToken)
    {
        EnterChange();
        try
        {
            if (_transaction != null)
            {
                throw new InvalidOperationException("A transaction is already active.");
            }

            cancellationToken.ThrowIfCancellationRequested();
            IClientSessionHandle session = await Database.StartSessionAsync(cancellationToken);
            try
            {
                session.StartTransaction(_options);
                _transaction = session;
            }
            catch
            {
                session.Dispose();
                throw;
            }
        }
        finally
        {
            ExitChange();
        }
    }

    internal async Task CommitAsync(CT cancellationToken)
    {
        EnterChange();
        try
        {
            if (_transaction == null)
            {
                throw new InvalidOperationException("There is no active transaction.");
            }

            EnsureUsable();
            // A cancelled or failed commit must not permit accidental writes outside the transaction.
            _requiresRollback = true;
            cancellationToken.ThrowIfCancellationRequested();
            await CommitWithRetryAsync(cancellationToken);
            ReleaseTransaction();
        }
        finally
        {
            ExitChange();
        }
    }

    private static bool CanReplay(MongoException error)
    {
        return error.HasErrorLabel("TransientTransactionError") &&
            !error.HasErrorLabel("UnknownTransactionCommitResult");
    }

    private async Task CommitWithRetryAsync(CT cancellationToken)
    {
        // Once the outcome is uncertain, only retry commit on the same session.
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                await _transaction.CommitTransactionAsync(cancellationToken);
                return;
            }
            catch (MongoException error) when (attempt == 1 && CanReplay(error))
            {
                throw new TransactionConflictException("The transaction was aborted at commit.", error);
            }
            catch (MongoException error) when (
                attempt < 3 && error.HasErrorLabel("UnknownTransactionCommitResult"))
            {
                await Task.Delay(20 * attempt, cancellationToken);
            }
        }
    }

    internal async Task RollbackAsync(CT cancellationToken)
    {
        EnterChange();
        try
        {
            await AbortAsync(cancellationToken);
        }
        finally
        {
            ExitChange();
        }
    }

    // A caller-owned transaction is never replayed by a repository. Only an independent
    // multi-document operation may use the driver's transaction retry loop.
    internal async Task<TResult> ExecuteAsync<TResult>(
        Func<IClientSessionHandle, CT, Task<TResult>> operation,
        CT cancellationToken,
        TransactionMode mode = TransactionMode.Optional)
    {
        IClientSessionHandle current;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_changingTransaction || (_transaction != null && _running != 0))
            {
                throw new InvalidOperationException("Await the current transaction operation first.");
            }

            EnsureUsable();
            current = _transaction;
            _running++;
        }

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (current != null)
            {
                return await operation(current, cancellationToken);
            }

            if (mode == TransactionMode.RequireActive)
            {
                throw new InvalidOperationException("This write requires an active transaction.");
            }

            // Independent commands can overlap. They must never share a mutable driver session.
            using IClientSessionHandle independent = await Database.StartSessionAsync(cancellationToken);
            if (mode == TransactionMode.JoinOrStart)
            {
                return await independent.WithTransactionAsync(operation, _options, cancellationToken);
            }

            return await operation(independent, cancellationToken);
        }
        catch (MongoException error) when (current != null && CanReplay(error))
        {
            _requiresRollback = true;
            throw new TransactionConflictException("The transaction must be restarted.", error);
        }
        catch
        {
            if (current != null)
            {
                _requiresRollback = true;
            }

            throw;
        }
        finally
        {
            lock (_gate)
            {
                _running--;
            }
        }
    }

    private void EnsureUsable()
    {
        if (_requiresRollback)
        {
            throw new InvalidOperationException("The transaction failed. Call RollbackAsync before continuing.");
        }
    }

    // Protect transitions without holding a lock across network calls. Independent reads may overlap.
    private void EnterChange()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            EnsureIdle();
            _changingTransaction = true;
        }
    }

    private void ExitChange()
    {
        lock (_gate)
        {
            _changingTransaction = false;
        }
    }

    private void EnsureIdle()
    {
        if (_changingTransaction || _running != 0)
        {
            throw new InvalidOperationException("Await outstanding operations before changing the transaction.");
        }
    }

    private async Task AbortAsync(CT cancellationToken)
    {
        try
        {
            if (_transaction?.IsInTransaction == true)
            {
                await _transaction.AbortTransactionAsync(cancellationToken);
            }
        }
        finally
        {
            ReleaseTransaction();
        }
    }

    private void ReleaseTransaction()
    {
        IClientSessionHandle session = _transaction;
        _transaction = null;
        _requiresRollback = false;
        session?.Dispose();
    }

    private bool TryDispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return false;
            }

            EnsureIdle();
            _disposed = true;
            return true;
        }
    }

    public void Dispose()
    {
        if (!TryDispose())
        {
            return;
        }

        try
        {
            if (_transaction?.IsInTransaction == true)
            {
                _transaction.AbortTransaction();
            }
        }
        finally
        {
            ReleaseTransaction();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (TryDispose())
        {
            await AbortAsync(CancellationToken.None);
        }
    }
}
