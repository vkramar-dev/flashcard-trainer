namespace KramarDev.FlashcardTrainer.IDAL.Learning.Dto;

public sealed class LearningCardDto
{
    public string Id { get; init; }

    public string FrontSide { get; init; }

    public string BackSide { get; init; }

    public int KnowCounter { get; init; }

    public int NotKnowCounter { get; init; }

    public bool IsLearnt { get; init; }
}
