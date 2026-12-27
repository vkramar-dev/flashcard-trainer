using KramarDev.FlashcardTrainer.IDAL.Learning;
using KramarDev.FlashcardTrainer.IDAL.Learning.Dto;

namespace KramarDev.FlashcardTrainer.UnitTests;

// Returns prepared query results. The queries themselves can be checked only on a real MongoDB.
internal sealed class FakeStatisticsUnitOfWork : ILearningUnitOfWork, ISetsRepository, ICardsRepository
{
    public SetDto[] AllSets { get; set; } = [];

    public SetCardCountsDto[] Counts { get; set; } = [];

    public SetHardestCardsDto[] Hardest { get; set; } = [];

    public IAccountRepository Accounts => throw new NotSupportedException();

    public ISetsRepository Sets => this;

    public ICardsRepository Cards => this;

    public ISettingsRepository Settings => throw new NotSupportedException();

    public ILockRepository Locks => throw new NotSupportedException();

    public Task<SetDto[]> GetAllAsync(string userName, CancellationToken cancellationToken)
    {
        return Task.FromResult(AllSets);
    }

    public Task<SetCardCountsDto[]> GetCountsBySetAsync(string userName, CancellationToken cancellationToken)
    {
        return Task.FromResult(Counts);
    }

    public Task<SetHardestCardsDto[]> GetHardestBySetAsync(
        string userName, int cardsPerSet, CancellationToken cancellationToken)
    {
        return Task.FromResult(Hardest);
    }

    public Task<SetDto> GetByIdAsync(string userName, string setId, CancellationToken cancellationToken)
    {
        throw new NotSupportedException();
    }

    public Task AdjustLearntCountAsync(
        string userName, string setId, int delta, CancellationToken cancellationToken)
    {
        throw new NotSupportedException();
    }

    public Task SetLastTrainedAsync(
        string userName, string setId, DateTime trainedUtc, CancellationToken cancellationToken)
    {
        throw new NotSupportedException();
    }

    public Task<string> CreateAsync(string userName, SetDto setDto, CancellationToken cancellationToken)
    {
        throw new NotSupportedException();
    }

    public Task UpdateAsync(string userName, SetDto setDto, CancellationToken cancellationToken)
    {
        throw new NotSupportedException();
    }

    public Task<long> GetUsedCharactersAsync(string userName, CancellationToken cancellationToken)
    {
        throw new NotSupportedException();
    }

    public Task RecordChangeAsync(
        string userName,
        string setId,
        long charactersDelta,
        DateTime modifiedUtc,
        CancellationToken cancellationToken)
    {
        throw new NotSupportedException();
    }

    public Task<bool> DeleteAsync(string userName, string setId, CancellationToken cancellationToken)
    {
        throw new NotSupportedException();
    }

    public Task<CardProgressDto?> GetProgressAsync(
        string userName, string cardId, CancellationToken cancellationToken)
    {
        throw new NotSupportedException();
    }

    public Task UpdateProgressAsync(
        string userName, string cardId, CardProgressDto progress, bool isKnown, CancellationToken cancellationToken)
    {
        throw new NotSupportedException();
    }

    public Task<LearningCardDto[]> GetBySetAsync(
        string userName, string setId, CancellationToken cancellationToken)
    {
        throw new NotSupportedException();
    }

    public Task<CardTextDto> GetTextAsync(
        string userName, string cardId, CancellationToken cancellationToken)
    {
        throw new NotSupportedException();
    }

    public Task AddAsync(
        string userName, string setId, CardTextDto[] cards, CancellationToken cancellationToken)
    {
        throw new NotSupportedException();
    }

    public Task UpdateTextsAsync(
        string userName, string setId, CardTextDto[] cards, CancellationToken cancellationToken)
    {
        throw new NotSupportedException();
    }

    public Task DeleteExceptAsync(
        string userName, string setId, string[] keptCardIds, CancellationToken cancellationToken)
    {
        throw new NotSupportedException();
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
}
