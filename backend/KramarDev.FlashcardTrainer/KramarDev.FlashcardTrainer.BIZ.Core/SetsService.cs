using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using KramarDev.FlashcardTrainer.IDAL.Learning;
using KramarDev.FlashcardTrainer.IDAL.Learning.Dto;

namespace KramarDev.FlashcardTrainer.BIZ.Core;

public sealed class SetsService : ISetsService
{
    internal const long AccountCharacterLimit = 1_000_000;

    private const int SetNameMaxLength = 100;
    private const int CardFrontMaxLength = 200;
    private const int CardBackMaxLength = 500;

    // How long a change waits for other changes of the same account, for example a large import.
    private static readonly TimeSpan _maxConflictWait = TimeSpan.FromSeconds(10);

    private readonly ILearningUnitOfWork _unitOfWork;

    public SetsService(ILearningUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<FullSetDto[]> GetSetsAsync(string userName, CT cancellationToken)
    {
        SetDto[] sets = await _unitOfWork.Sets.GetAllAsync(userName, cancellationToken);
        return Array.ConvertAll(sets, ToFullSet);
    }

    public async Task<FullSetDto> CreateOrUpdateAsync(
        string userName, SetWithCardsDto setWithCards, CT cancellationToken)
    {
        EnsureNameIsValid(setWithCards.Name);
        EnsureCardsAreValid(setWithCards.Cards);
        EnsureFrontsAreUnique(setWithCards.Cards.Select(card => card.Front));

        return await SaveAsync(
            () => string.IsNullOrEmpty(setWithCards.Id)
                ? CreateAsync(userName, setWithCards, cancellationToken)
                : UpdateAsync(userName, setWithCards, cancellationToken),
            cancellationToken);
    }

    public async Task<SetWithCardsDto> GetSetWithCardsAsync(string userName, string setId, CT cancellationToken)
    {
        SetDto set = await _unitOfWork.Sets.GetByIdAsync(userName, setId, cancellationToken);
        if (set == null)
        {
            return null;
        }

        LearningCardDto[] cards = await _unitOfWork.Cards.GetBySetAsync(userName, setId, cancellationToken);

        return new SetWithCardsDto
        {
            Id = set.Id,
            Name = set.SetName,
            Cards = Array.ConvertAll(cards, ToCard)
        };
    }

    // Needs no account lock: deleting only frees characters,
    // and a parallel change of the same set conflicts on the set itself.
    public async Task<int> DeleteSetAsync(string userName, string setId, CT cancellationToken)
    {
        return await _unitOfWork.Sets.DeleteAsync(userName, setId, cancellationToken) ? 1 : 0;
    }

    public async Task<ImportResultDto> ImportAsync(
        string userName,
        string setId,
        bool append,
        CardDto[] cards,
        CT cancellationToken)
    {
        EnsureCardsAreValid(cards);

        return await SaveAsync(
            () => AddImportedCardsAsync(userName, setId, append, cards, cancellationToken),
            cancellationToken);
    }

    public async Task<ExportDataDto> ExportAsync(string userName, string setId, CT cancellationToken)
    {
        SetDto set = await _unitOfWork.Sets.GetByIdAsync(userName, setId, cancellationToken)
            ?? throw new NotFoundException(LearningErrorCodes.SetNotFound, "Set not found.");

        LearningCardDto[] cards = await _unitOfWork.Cards.GetBySetAsync(userName, setId, cancellationToken);

        return new ExportDataDto
        {
            Name = set.SetName,
            Cards = Array.ConvertAll(cards, card => new ExportCardDto
            {
                Front = card.FrontSide,
                Back = card.BackSide
            })
        };
    }

    public async Task<CardDto> UpdateCardSideAsync(
        string userName,
        string cardId,
        UpdateCardSideDto model,
        CT cancellationToken)
    {
        string text = GetValidText(model);

        return await SaveAsync(
            () => ReplaceCardSideAsync(userName, cardId, model.IsFrontSide, text, cancellationToken),
            cancellationToken);
    }

    public async Task<StorageUsageDto> GetStorageUsageAsync(string userName, CT cancellationToken)
    {
        return new StorageUsageDto
        {
            UsedCharacters = await _unitOfWork.Sets.GetUsedCharactersAsync(userName, cancellationToken),
            CharacterLimit = AccountCharacterLimit
        };
    }

    internal static void EnsureWithinAccountLimit(long accountUsedBefore, long usedBefore, long usedAfter)
    {
        long accountUsedAfter = accountUsedBefore - usedBefore + usedAfter;

        // An account over the limit can still be edited as long as it does not grow.
        if (usedAfter <= usedBefore || accountUsedAfter <= AccountCharacterLimit)
        {
            return;
        }

        throw new AccountLimitException(AccountCharacterLimit, accountUsedAfter);
    }

    private static string GetValidText(UpdateCardSideDto model)
    {
        if (model.Text == null)
        {
            throw new ValidationException("Text is required.");
        }

        if (!model.IsFrontSide)
        {
            EnsureBackIsValid(model.Text);
            return model.Text;
        }

        string front = model.Text.Trim();
        EnsureFrontIsValid(front);
        return front;
    }

    private static void EnsureNameIsValid(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ValidationException("Enter a set name.");
        }

        if (name.Length > SetNameMaxLength)
        {
            throw new ValidationException($"Set name cannot be longer than {SetNameMaxLength} characters.");
        }
    }

    private static void EnsureCardsAreValid(CardDto[] cards)
    {
        if (cards == null)
        {
            throw new ValidationException("Cards are required.");
        }

        foreach (CardDto card in cards)
        {
            EnsureFrontIsValid(card?.Front);
            EnsureBackIsValid(card.Back);
        }
    }

    private static void EnsureFrontIsValid(string front)
    {
        if (string.IsNullOrWhiteSpace(front))
        {
            throw new ValidationException("Enter a front value.");
        }

        if (front.Length > CardFrontMaxLength)
        {
            throw new ValidationException($"Front text cannot be longer than {CardFrontMaxLength} characters.");
        }
    }

    private static void EnsureBackIsValid(string back)
    {
        if (back?.Length > CardBackMaxLength)
        {
            throw new ValidationException($"Back text cannot be longer than {CardBackMaxLength} characters.");
        }
    }

    // The database does not check this. A set is changed only under the account lock, so between this check
    // and saving no other change can add the same front.
    private static void EnsureFrontsAreUnique(IEnumerable<string> fronts)
    {
        HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string front in fronts)
        {
            if (!seen.Add(front))
            {
                throw new DuplicateFrontException(front);
            }
        }
    }

    private async Task EnsureWithinAccountLimitAsync(
        string userName, long usedBefore, long usedAfter, CT cancellationToken)
    {
        long accountUsed = await _unitOfWork.Sets.GetUsedCharactersAsync(userName, cancellationToken);
        EnsureWithinAccountLimit(accountUsed, usedBefore, usedAfter);
    }

    private async Task<FullSetDto> CreateAsync(string userName, SetWithCardsDto model, CT cancellationToken)
    {
        await _unitOfWork.Locks.LockAccountAsync(userName, cancellationToken);

        long used = CountCharacters(model.Cards);
        await EnsureWithinAccountLimitAsync(userName, 0, used, cancellationToken);

        DateTime now = DateTime.UtcNow;
        SetDto set = new SetDto
        {
            SetName = model.Name,
            Created = now,
            Modified = now,
            TotalCards = model.Cards.Length,
            UsedCharacters = used
        };

        string setId = await _unitOfWork.Sets.CreateAsync(userName, set, cancellationToken);
        await AddCardsAsync(userName, setId, model.Cards, cancellationToken);

        return ToFullSet(await _unitOfWork.Sets.GetByIdAsync(userName, setId, cancellationToken));
    }

    private async Task<FullSetDto> UpdateAsync(string userName, SetWithCardsDto model, CT cancellationToken)
    {
        await _unitOfWork.Locks.LockAccountAsync(userName, cancellationToken);

        SetDto set = await _unitOfWork.Sets.GetByIdAsync(userName, model.Id, cancellationToken)
            ?? throw new NotFoundException(LearningErrorCodes.SetNotFound, "Set not found.");

        LearningCardDto[] saved = await _unitOfWork.Cards.GetBySetAsync(userName, set.Id, cancellationToken);
        Dictionary<string, LearningCardDto> savedById = saved.ToDictionary(card => card.Id);

        Dictionary<string, LearningCardDto> kept = new Dictionary<string, LearningCardDto>(saved.Length);
        List<CardTextDto> changed = new List<CardTextDto>();
        List<CardDto> added = new List<CardDto>();

        foreach (CardDto card in model.Cards)
        {
            if (string.IsNullOrEmpty(card.Id))
            {
                added.Add(card);
                continue;
            }

            LearningCardDto savedCard = savedById.GetValueOrDefault(card.Id)
                ?? throw new NotFoundException(LearningErrorCodes.CardNotFound, "Card not found.");

            if (!kept.TryAdd(card.Id, savedCard))
            {
                throw new ValidationException("The same card is listed twice.");
            }

            if (savedCard.FrontSide != card.Front || savedCard.BackSide != card.Back)
            {
                changed.Add(ToCardText(set.Id, card));
            }
        }

        long used = CountCharacters(model.Cards);
        await EnsureWithinAccountLimitAsync(userName, set.UsedCharacters, used, cancellationToken);

        if (kept.Count < saved.Length)
        {
            await _unitOfWork.Cards.DeleteExceptAsync(userName, set.Id, kept.Keys.ToArray(), cancellationToken);
        }

        if (changed.Count > 0)
        {
            await _unitOfWork.Cards.UpdateTextsAsync(userName, set.Id, changed.ToArray(), cancellationToken);
        }

        await AddCardsAsync(userName, set.Id, added.ToArray(), cancellationToken);

        return await SaveSetAsync(userName, new SetDto
        {
            Id = set.Id,
            SetName = model.Name,
            Modified = DateTime.UtcNow,
            TotalCards = model.Cards.Length,
            LearntCards = kept.Values.Count(card => card.IsLearnt),
            UsedCharacters = used
        }, cancellationToken);
    }

    private async Task<ImportResultDto> AddImportedCardsAsync(
        string userName, string setId, bool append, CardDto[] cards, CT cancellationToken)
    {
        await _unitOfWork.Locks.LockAccountAsync(userName, cancellationToken);

        SetDto set = await _unitOfWork.Sets.GetByIdAsync(userName, setId, cancellationToken)
            ?? throw new NotFoundException(LearningErrorCodes.SetNotFound, "Set not found.");

        LearningCardDto[] kept = append
            ? await _unitOfWork.Cards.GetBySetAsync(userName, set.Id, cancellationToken)
            : Array.Empty<LearningCardDto>();

        long used = kept.Sum(card => CountCharacters(card.FrontSide, card.BackSide)) + CountCharacters(cards);
        await EnsureWithinAccountLimitAsync(userName, set.UsedCharacters, used, cancellationToken);
        EnsureFrontsAreUnique(kept.Select(card => card.FrontSide).Concat(cards.Select(card => card.Front)));

        if (!append)
        {
            await _unitOfWork.Cards.DeleteExceptAsync(userName, set.Id, Array.Empty<string>(), cancellationToken);
        }

        await AddCardsAsync(userName, set.Id, cards, cancellationToken);

        FullSetDto saved = await SaveSetAsync(userName, new SetDto
        {
            Id = set.Id,
            SetName = set.SetName,
            Modified = DateTime.UtcNow,
            TotalCards = kept.Length + cards.Length,
            LearntCards = kept.Count(card => card.IsLearnt),
            UsedCharacters = used
        }, cancellationToken);

        LearningCardDto[] savedCards =
            await _unitOfWork.Cards.GetBySetAsync(userName, set.Id, cancellationToken);

        return new ImportResultDto
        {
            Imported = cards.Length,
            Set = new FullSetWithCardsDto
            {
                Id = saved.Id,
                Name = saved.Name,
                TotalCards = saved.TotalCards,
                LearntCards = saved.LearntCards,
                Created = saved.Created,
                Modified = saved.Modified,
                LastTrained = saved.LastTrained,
                UsedCharacters = saved.UsedCharacters,
                Cards = Array.ConvertAll(savedCards, ToCard)
            }
        };
    }

    private async Task AddCardsAsync(string userName, string setId, CardDto[] cards, CT cancellationToken)
    {
        if (cards.Length > 0)
        {
            await _unitOfWork.Cards.AddAsync(
                userName, setId, Array.ConvertAll(cards, card => ToCardText(setId, card)), cancellationToken);
        }
    }

    private async Task<FullSetDto> SaveSetAsync(string userName, SetDto set, CT cancellationToken)
    {
        await _unitOfWork.Sets.UpdateAsync(userName, set, cancellationToken);
        return ToFullSet(await _unitOfWork.Sets.GetByIdAsync(userName, set.Id, cancellationToken));
    }

    private async Task<CardDto> ReplaceCardSideAsync(
        string userName, string cardId, bool isFrontSide, string text, CT cancellationToken)
    {
        // Without the lock two changes could both pass the checks below.
        await _unitOfWork.Locks.LockAccountAsync(userName, cancellationToken);

        CardTextDto card = await _unitOfWork.Cards.GetTextAsync(userName, cardId, cancellationToken)
            ?? throw new NotFoundException(LearningErrorCodes.CardNotFound, "Card not found.");

        CardTextDto changed = new CardTextDto
        {
            Id = card.Id,
            SetId = card.SetId,
            FrontSide = isFrontSide ? text : card.FrontSide,
            BackSide = isFrontSide ? card.BackSide : text
        };

        long usedBefore = CountCharacters(card.FrontSide, card.BackSide);
        long usedAfter = CountCharacters(changed.FrontSide, changed.BackSide);
        await EnsureWithinAccountLimitAsync(userName, usedBefore, usedAfter, cancellationToken);

        if (isFrontSide)
        {
            LearningCardDto[] cards =
                await _unitOfWork.Cards.GetBySetAsync(userName, card.SetId, cancellationToken);
            EnsureFrontsAreUnique(cards
                .Where(other => other.Id != card.Id)
                .Select(other => other.FrontSide)
                .Append(text));
        }

        await _unitOfWork.Cards.UpdateTextsAsync(userName, card.SetId, [changed], cancellationToken);
        await _unitOfWork.Sets.RecordChangeAsync(
            userName, card.SetId, usedAfter - usedBefore, DateTime.UtcNow, cancellationToken);

        return new CardDto
        {
            Id = changed.Id,
            Front = changed.FrontSide,
            Back = changed.BackSide ?? ""
        };
    }

    // Runs the change in a transaction and repeats it from the start after a conflict.
    private async Task<TResult> SaveAsync<TResult>(Func<Task<TResult>> change, CT cancellationToken)
    {
        long started = Stopwatch.GetTimestamp();
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                return await SaveOnceAsync(change, cancellationToken);
            }
            catch (TransactionConflictException) when (Stopwatch.GetElapsedTime(started) < _maxConflictWait)
            {
                int maxDelay = Math.Min(10 * attempt, 200);
                await Task.Delay(Random.Shared.Next(1, maxDelay + 1), cancellationToken);
            }
        }
    }

    private async Task<TResult> SaveOnceAsync<TResult>(Func<Task<TResult>> change, CT cancellationToken)
    {
        await _unitOfWork.BeginTransactionAsync(cancellationToken);
        bool committed = false;
        try
        {
            TResult result = await change();
            await _unitOfWork.CommitAsync(cancellationToken);
            committed = true;
            return result;
        }
        finally
        {
            if (!committed)
            {
                await _unitOfWork.RollbackAsync(CancellationToken.None);
            }
        }
    }

    private static long CountCharacters(CardDto[] cards)
    {
        return cards.Sum(card => CountCharacters(card.Front, card.Back));
    }

    private static long CountCharacters(string front, string back)
    {
        return (front?.Length ?? 0) + (back?.Length ?? 0);
    }

    private static CardTextDto ToCardText(string setId, CardDto card)
    {
        return new CardTextDto
        {
            Id = card.Id,
            SetId = setId,
            FrontSide = card.Front,
            BackSide = card.Back
        };
    }

    private static CardDto ToCard(LearningCardDto card)
    {
        return new CardDto
        {
            Id = card.Id,
            Front = card.FrontSide,
            Back = card.BackSide
        };
    }

    private static FullSetDto ToFullSet(SetDto set)
    {
        return new FullSetDto
        {
            Id = set.Id,
            Name = set.SetName,
            TotalCards = set.TotalCards,
            LearntCards = set.LearntCards,
            Created = set.Created,
            Modified = set.Modified,
            LastTrained = set.LastTrained,
            UsedCharacters = set.UsedCharacters
        };
    }
}
