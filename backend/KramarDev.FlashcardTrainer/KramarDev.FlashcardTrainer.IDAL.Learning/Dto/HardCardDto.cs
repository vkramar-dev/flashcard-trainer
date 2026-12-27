namespace KramarDev.FlashcardTrainer.IDAL.Learning.Dto;

public sealed class HardCardDto
{
    public string Id { get; init; }

    public string FrontSide { get; init; }

    public string BackSide { get; init; }

    public int TotalKnow { get; init; }

    public int TotalNotKnow { get; init; }
}
