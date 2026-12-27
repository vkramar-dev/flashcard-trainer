using KramarDev.FlashcardTrainer.DAL.Learning.Database;
using KramarDev.FlashcardTrainer.IDAL.Learning;
using Microsoft.Extensions.Configuration;

namespace KramarDev.FlashcardTrainer.DAL.Learning;

// The only public type of this assembly: replacing the storage must not affect other projects.
public sealed class LearningUnitOfWork : ILearningUnitOfWork
{
    private const string ConnectionStringName = "FC_LearningDb";

    private readonly LearningSession _session;

    public LearningUnitOfWork(IConfiguration configuration)
    {
        _session = new LearningSession(LearningDb.GetShared(GetConnectionString(configuration)));
        Accounts = new AccountRepository(_session);
        Settings = new SettingsRepository(_session);
        Sets = new SetsRepository(_session);
        Cards = new CardsRepository(_session);
        Locks = new LockRepository(_session);
    }

    public IAccountRepository Accounts { get; }

    public ISettingsRepository Settings { get; }

    public ISetsRepository Sets { get; }

    public ICardsRepository Cards { get; }

    public ILockRepository Locks { get; }

    public Task InitializeAsync(CT cancellationToken)
    {
        return _session.Database.InitializeAsync(cancellationToken);
    }

    public Task BeginTransactionAsync(CT cancellationToken)
    {
        return _session.BeginTransactionAsync(cancellationToken);
    }

    public Task CommitAsync(CT cancellationToken)
    {
        return _session.CommitAsync(cancellationToken);
    }

    public Task RollbackAsync(CT cancellationToken)
    {
        return _session.RollbackAsync(cancellationToken);
    }

    public void Dispose()
    {
        _session.Dispose();
    }

    public ValueTask DisposeAsync()
    {
        return _session.DisposeAsync();
    }

    private static string GetConnectionString(IConfiguration configuration)
    {
        string value = configuration.GetConnectionString(ConnectionStringName);

        // appsettings.json holds "***" placeholders; the real values come from the environment.
        if (string.IsNullOrWhiteSpace(value) || value.Contains("***", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Connection string '{ConnectionStringName}' is not configured. " +
                $"Set the ConnectionStrings__{ConnectionStringName} environment variable.");
        }

        return value;
    }
}
