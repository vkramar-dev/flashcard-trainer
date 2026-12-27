namespace KramarDev.FlashcardTrainer.IBIZ.Core.Dto;

public class SetStatisticsDto
{
    public string SetId { get; set; }

    public string SetName { get; set; }

    public int TotalCards { get; set; }

    public int LearntCards { get; set; }

    public int TotalCardsShown { get; set; }

    public FullCardDto[] HardestCards { get; set; }
}
