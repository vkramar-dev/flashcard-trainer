namespace KramarDev.FlashcardTrainer.IDAL.Learning.Dto;

public sealed class SetHardestCardsDto
{
    public string SetId { get; init; }

    public HardCardDto[] Cards { get; init; }
}
