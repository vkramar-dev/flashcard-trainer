namespace KramarDev.FlashcardTrainer.IDAL.Learning.Dto;

public sealed class SetCardCountsDto
{
    public string SetId { get; init; }

    public int TotalCards { get; init; }

    public int LearntCards { get; init; }

    // Only GetCountsBySetAsync fills it.
    public int TotalShown { get; init; }
}
