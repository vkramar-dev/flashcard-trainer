using KramarDev.FlashcardTrainer.IDAL.Learning;
using KramarDev.FlashcardTrainer.IDAL.Learning.Dto;

namespace KramarDev.FlashcardTrainer.BIZ.Core;

public sealed class TrainingService : ITrainingService
{
    private const int MaxAnswerAttempts = 5;
    private const int LearntThreshold = 2;
    private const int CounterLimit = 8;
    private const int CounterDivisor = 4;
    private readonly ILearningUnitOfWork _unitOfWork;

    public TrainingService(ILearningUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<CardDto[]> StartAsync(
        string userName, string setId, bool shouldHide, CT cancellationToken)
    {
        if (await _unitOfWork.Sets.GetByIdAsync(userName, setId, cancellationToken) == null)
        {
            throw new NotFoundException(LearningErrorCodes.SetNotFound, "Set not found.");
        }

        LearningCardDto[] cards = await _unitOfWork.Cards.GetBySetAsync(userName, setId, cancellationToken);
        if (cards.Length == 0)
        {
            throw new NotFoundException(LearningErrorCodes.NoCards, "No cards available for training.");
        }

        UserSettingsDto settings =
            await _unitOfWork.Settings.GetAsync(userName, cancellationToken) ?? SettingsService.Defaults;

        CardDto[] selected = SelectCards(cards, shouldHide, settings.MaxCardsPerTrainingSession);
        await _unitOfWork.Sets.SetLastTrainedAsync(userName, setId, DateTime.UtcNow, cancellationToken);

        return selected;
    }

    public async Task<bool> AnswerAsync(string userName, string cardId, bool isKnown, CT cancellationToken)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                return await AnswerOnceAsync(userName, cardId, isKnown, cancellationToken);
            }
            catch (TransactionConflictException) when (attempt < MaxAnswerAttempts)
            {
                // A competing answer may have changed both counters. Read them again.
                await Task.Delay(Random.Shared.Next(1, 10 * attempt + 1), cancellationToken);
            }
        }
    }

    private async Task<bool> AnswerOnceAsync(string userName, string cardId, bool isKnown, CT cancellationToken)
    {
        await _unitOfWork.BeginTransactionAsync(cancellationToken);
        bool committed = false;
        try
        {
            CardProgressDto? progress = await _unitOfWork.Cards.GetProgressAsync(
                userName, cardId, cancellationToken);

            if (!progress.HasValue)
            {
                return false;
            }

            CardProgressDto current = progress.Value;
            CardProgressDto updated = ApplyAnswer(current, isKnown);

            await _unitOfWork.Cards.UpdateProgressAsync(userName, cardId, updated, isKnown, cancellationToken);

            if (updated.IsLearnt != current.IsLearnt)
            {
                int delta = updated.IsLearnt ? 1 : -1;
                await _unitOfWork.Sets.AdjustLearntCountAsync(userName, current.SetId, delta, cancellationToken);
            }

            await _unitOfWork.CommitAsync(cancellationToken);
            committed = true;
            return true;
        }
        finally
        {
            if (!committed)
            {
                await _unitOfWork.RollbackAsync(CancellationToken.None);
            }
        }
    }

    internal static CardDto[] SelectCards(LearningCardDto[] cards, bool hideKnownCards, int maxCards)
    {
        List<LearningCardDto> selected = new List<LearningCardDto>(cards.Length);
        List<LearningCardDto> skipped = new List<LearningCardDto>();

        foreach (LearningCardDto card in cards)
        {
            if (!hideKnownCards || Random.Shared.Next(GetSelectionRange(card)) == 0)
            {
                selected.Add(card);
            }
            else
            {
                skipped.Add(card);
            }
        }

        // Too few cards were selected: add skipped ones while the set has them.
        int missing = Math.Min(SettingsService.MinCardsPerTrainingSession - selected.Count, skipped.Count);
        if (missing > 0)
        {
            selected.AddRange(skipped.GetRange(0, missing));
        }

        LearningCardDto[] shuffled = selected.ToArray();
        Random.Shared.Shuffle(shuffled);

        // Zero means no limit.
        int count = maxCards == 0 ? shuffled.Length : Math.Min(maxCards, shuffled.Length);
        CardDto[] result = new CardDto[count];
        for (int i = 0; i < count; i++)
        {
            result[i] = new CardDto
            {
                Id = shuffled[i].Id,
                Front = shuffled[i].FrontSide,
                Back = shuffled[i].BackSide
            };
        }

        return result;
    }

    // The card is selected with a chance of one in this number. Zero and one mean always.
    internal static int GetSelectionRange(LearningCardDto card)
    {
        // Learned cards are less likely to be selected.
        int coefficient = card.IsLearnt ? 2 : 1;

        return card.KnowCounter * coefficient / (card.NotKnowCounter + 1);
    }

    // When one of the counters reaches the limit, both are divided,
    // so recent answers mean more than old ones.
    internal static CardProgressDto ApplyAnswer(CardProgressDto current, bool isKnown)
    {
        int know = current.KnowCounter;
        int notKnow = current.NotKnowCounter;

        if (isKnown)
        {
            know++;
        }
        else
        {
            notKnow++;
        }

        if (know >= CounterLimit || notKnow >= CounterLimit)
        {
            // Preserve the status *after* applying this answer, before rescaling.
            bool learntBeforeScaling = know > notKnow + LearntThreshold;
            know /= CounterDivisor;
            notKnow /= CounterDivisor;
            if (learntBeforeScaling)
            {
                know = Math.Max(know, notKnow + LearntThreshold + 1);
            }
        }

        return new CardProgressDto
        {
            SetId = current.SetId,
            KnowCounter = know,
            NotKnowCounter = notKnow,
            IsLearnt = know > notKnow + LearntThreshold
        };
    }
}
