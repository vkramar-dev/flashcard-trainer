using KramarDev.FlashcardTrainer.IDAL.Learning;
using KramarDev.FlashcardTrainer.IDAL.Learning.Dto;

namespace KramarDev.FlashcardTrainer.UnitTests;

// Behaves like the real repository: a change of a missing record saves nothing and returns false.
internal sealed class FakeSettingsUnitOfWork : ILearningUnitOfWork, ISettingsRepository
{
    public Dictionary<string, UserSettingsDto> Rows { get; } = [];

    // Simulates another request that creates the record between two calls.
    public UserSettingsDto CreatedByAnotherRequest { get; set; }

    public IAccountRepository Accounts => throw new NotSupportedException();

    public ISettingsRepository Settings => this;

    public ISetsRepository Sets => throw new NotSupportedException();

    public ICardsRepository Cards => throw new NotSupportedException();

    public ILockRepository Locks => throw new NotSupportedException();

    public Task<UserSettingsDto> GetAsync(string userName, CancellationToken cancellationToken)
    {
        return Task.FromResult(Rows.GetValueOrDefault(userName));
    }

    public Task<bool> CreateIfMissingAsync(
        string userName,
        UserSettingsDto settings,
        CancellationToken cancellationToken)
    {
        if (CreatedByAnotherRequest != null)
        {
            Rows[userName] = CreatedByAnotherRequest;
        }

        return Task.FromResult(Rows.TryAdd(userName, settings));
    }

    public Task<bool> SetColorSchemeAsync(
        string userName,
        string colorScheme,
        CancellationToken cancellationToken)
    {
        return UpdateAsync(userName, row => new UserSettingsDto
        {
            ColorScheme = colorScheme,
            HideKnownCards = row.HideKnownCards,
            MaxCardsPerTrainingSession = row.MaxCardsPerTrainingSession
        });
    }

    public Task<bool> SetHideKnownCardsAsync(
        string userName,
        bool hideKnownCards,
        CancellationToken cancellationToken)
    {
        return UpdateAsync(userName, row => new UserSettingsDto
        {
            ColorScheme = row.ColorScheme,
            HideKnownCards = hideKnownCards,
            MaxCardsPerTrainingSession = row.MaxCardsPerTrainingSession
        });
    }

    public Task<bool> SetMaxCardsPerTrainingSessionAsync(
        string userName,
        int maxCardsPerTrainingSession,
        CancellationToken cancellationToken)
    {
        return UpdateAsync(userName, row => new UserSettingsDto
        {
            ColorScheme = row.ColorScheme,
            HideKnownCards = row.HideKnownCards,
            MaxCardsPerTrainingSession = maxCardsPerTrainingSession
        });
    }

    public Task InitializeAsync(CancellationToken cancellationToken)
    {
        throw new NotSupportedException();
    }

    public Task BeginTransactionAsync(CancellationToken cancellationToken)
    {
        throw new NotSupportedException();
    }

    public Task CommitAsync(CancellationToken cancellationToken)
    {
        throw new NotSupportedException();
    }

    public Task RollbackAsync(CancellationToken cancellationToken)
    {
        throw new NotSupportedException();
    }

    public void Dispose()
    {
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    private Task<bool> UpdateAsync(string userName, Func<UserSettingsDto, UserSettingsDto> change)
    {
        if (!Rows.TryGetValue(userName, out UserSettingsDto row))
        {
            return Task.FromResult(false);
        }

        Rows[userName] = change(row);
        return Task.FromResult(true);
    }
}
