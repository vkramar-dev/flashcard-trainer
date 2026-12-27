using KramarDev.FlashcardTrainer.IDAL.Learning;
using KramarDev.FlashcardTrainer.IDAL.Learning.Dto;

namespace KramarDev.FlashcardTrainer.UnitTests;

// One account with one set. Records the calls that belong to a transaction in their order.
// Changes are visible to later reads, but a rollback does not undo them.
internal sealed class FakeSetsUnitOfWork
    : ILearningUnitOfWork, ISetsRepository, ICardsRepository, ILockRepository
{
    public SetDto Set { get; set; }

    public LearningCardDto[] SetCards { get; set; } = [];

    public CardTextDto Card { get; set; }

    public long UsedCharacters { get; set; }

    // How many times the transaction is aborted by another one before it succeeds.
    public int Conflicts { get; set; }

    public List<string> Calls { get; } = [];

    public CardTextDto SavedCard { get; private set; }

    public long? SavedDelta { get; private set; }

    public IAccountRepository Accounts => throw new NotSupportedException();

    public ISetsRepository Sets => this;

    public ICardsRepository Cards => this;

    public ILockRepository Locks => this;

    public ISettingsRepository Settings => throw new NotSupportedException();

    public Task<SetDto[]> GetAllAsync(string userName, CancellationToken cancellationToken)
    {
        return Task.FromResult(Set == null ? [] : new[] { Set });
    }

    public Task<SetDto> GetByIdAsync(string userName, string setId, CancellationToken cancellationToken)
    {
        return Task.FromResult(Set?.Id == setId ? Set : null);
    }

    public Task<LearningCardDto[]> GetBySetAsync(
        string userName, string setId, CancellationToken cancellationToken)
    {
        return Task.FromResult(SetCards);
    }

    public Task<bool> DeleteAsync(string userName, string setId, CancellationToken cancellationToken)
    {
        return Task.FromResult(Set?.Id == setId);
    }

    public Task BeginTransactionAsync(CancellationToken cancellationToken)
    {
        Calls.Add("begin");
        return Task.CompletedTask;
    }

    public Task LockAccountAsync(string userName, CancellationToken cancellationToken)
    {
        Calls.Add("lock");
        if (Conflicts > 0)
        {
            Conflicts--;
            throw new TransactionConflictException();
        }

        return Task.CompletedTask;
    }

    public Task<CardTextDto> GetTextAsync(
        string userName, string cardId, CancellationToken cancellationToken)
    {
        Calls.Add("read card");
        return Task.FromResult(Card?.Id == cardId ? Card : null);
    }

    public Task<long> GetUsedCharactersAsync(string userName, CancellationToken cancellationToken)
    {
        Calls.Add("read usage");
        return Task.FromResult(UsedCharacters);
    }

    public Task UpdateTextsAsync(
        string userName, string setId, CardTextDto[] cards, CancellationToken cancellationToken)
    {
        Calls.Add("save " + cards.Length);
        SavedCard = cards[0];
        foreach (CardTextDto card in cards)
        {
            SetCards = Array.ConvertAll(SetCards, saved => saved.Id == card.Id
                ? new LearningCardDto
                {
                    Id = card.Id,
                    FrontSide = card.FrontSide,
                    BackSide = card.BackSide,
                    IsLearnt = saved.IsLearnt
                }
                : saved);
        }

        return Task.CompletedTask;
    }

    public Task AddAsync(
        string userName, string setId, CardTextDto[] cards, CancellationToken cancellationToken)
    {
        Calls.Add("add " + cards.Length);
        int count = SetCards.Length;
        SetCards =
        [
            .. SetCards,
            .. cards.Select((card, index) => new LearningCardDto
            {
                Id = "new" + (count + index),
                FrontSide = card.FrontSide,
                BackSide = card.BackSide
            })
        ];
        return Task.CompletedTask;
    }

    public Task DeleteExceptAsync(
        string userName, string setId, string[] keptCardIds, CancellationToken cancellationToken)
    {
        Calls.Add("delete except " + keptCardIds.Length);
        SetCards = SetCards.Where(card => keptCardIds.Contains(card.Id)).ToArray();
        return Task.CompletedTask;
    }

    public Task<string> CreateAsync(string userName, SetDto setDto, CancellationToken cancellationToken)
    {
        Calls.Add("create set");
        Set = Copy("created", setDto, setDto.Created);
        return Task.FromResult(Set.Id);
    }

    public Task UpdateAsync(string userName, SetDto setDto, CancellationToken cancellationToken)
    {
        Calls.Add("update set");
        Set = Copy(setDto.Id, setDto, Set.Created);
        return Task.CompletedTask;
    }

    public Task RecordChangeAsync(
        string userName,
        string setId,
        long charactersDelta,
        DateTime modifiedUtc,
        CancellationToken cancellationToken)
    {
        Calls.Add("save set " + setId);
        SavedDelta = charactersDelta;
        return Task.CompletedTask;
    }

    public Task CommitAsync(CancellationToken cancellationToken)
    {
        Calls.Add("commit");
        return Task.CompletedTask;
    }

    public Task RollbackAsync(CancellationToken cancellationToken)
    {
        Calls.Add("rollback");
        return Task.CompletedTask;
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

    public Task<SetCardCountsDto[]> GetCountsBySetAsync(string userName, CancellationToken cancellationToken)
    {
        throw new NotSupportedException();
    }

    public Task<SetHardestCardsDto[]> GetHardestBySetAsync(
        string userName, int cardsPerSet, CancellationToken cancellationToken)
    {
        throw new NotSupportedException();
    }

    public Task InitializeAsync(CancellationToken cancellationToken)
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

    private static SetDto Copy(string id, SetDto set, DateTime created)
    {
        return new SetDto
        {
            Id = id,
            SetName = set.SetName,
            Created = created,
            Modified = set.Modified,
            TotalCards = set.TotalCards,
            LearntCards = set.LearntCards,
            UsedCharacters = set.UsedCharacters
        };
    }
}
