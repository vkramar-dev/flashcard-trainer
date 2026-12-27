namespace KramarDev.FlashcardTrainer.IDAL.Learning.Dto;

public readonly struct CardProgressDto
{
    public string SetId { get; init; }

    public int KnowCounter { get; init; }

    public int NotKnowCounter { get; init; }

    public bool IsLearnt { get; init; }
}
