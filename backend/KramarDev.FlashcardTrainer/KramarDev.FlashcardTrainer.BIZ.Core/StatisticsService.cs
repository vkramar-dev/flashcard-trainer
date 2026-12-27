using KramarDev.FlashcardTrainer.IDAL.Learning;
using KramarDev.FlashcardTrainer.IDAL.Learning.Dto;

namespace KramarDev.FlashcardTrainer.BIZ.Core;

public sealed class StatisticsService : IStatisticsService
{
    private const int HardestCardsPerSet = 3;

    private readonly ILearningUnitOfWork _unitOfWork;

    public StatisticsService(ILearningUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<SetStatisticsDto[]> GetStatisticsAsync(string userName, CT cancellationToken)
    {
        SetDto[] sets = await _unitOfWork.Sets.GetAllAsync(userName, cancellationToken);
        SetCardCountsDto[] counts = await _unitOfWork.Cards.GetCountsBySetAsync(userName, cancellationToken);
        SetHardestCardsDto[] hardest = await _unitOfWork.Cards.GetHardestBySetAsync(
            userName, HardestCardsPerSet, cancellationToken);

        Dictionary<string, SetCardCountsDto> countsBySet = counts.ToDictionary(item => item.SetId);
        Dictionary<string, SetHardestCardsDto> hardestBySet = hardest.ToDictionary(item => item.SetId);

        SetStatisticsDto[] statistics = new SetStatisticsDto[sets.Length];
        for (int i = 0; i < sets.Length; i++)
        {
            // Both are missing for a set without cards, the second one also for a set without hard cards.
            SetCardCountsDto setCounts = countsBySet.GetValueOrDefault(sets[i].Id);
            SetHardestCardsDto setHardest = hardestBySet.GetValueOrDefault(sets[i].Id);

            statistics[i] = new SetStatisticsDto
            {
                SetId = sets[i].Id,
                SetName = sets[i].SetName,
                TotalCards = setCounts?.TotalCards ?? 0,
                LearntCards = setCounts?.LearntCards ?? 0,
                TotalCardsShown = setCounts?.TotalShown ?? 0,
                HardestCards = setHardest == null
                    ? Array.Empty<FullCardDto>()
                    : Array.ConvertAll(setHardest.Cards, ToFullCard)
            };
        }

        return statistics;
    }

    private static FullCardDto ToFullCard(HardCardDto card)
    {
        return new FullCardDto
        {
            Id = card.Id,
            Front = card.FrontSide,
            Back = card.BackSide,
            UnknownCount = card.TotalNotKnow,
            ShownCount = card.TotalKnow + card.TotalNotKnow
        };
    }
}
