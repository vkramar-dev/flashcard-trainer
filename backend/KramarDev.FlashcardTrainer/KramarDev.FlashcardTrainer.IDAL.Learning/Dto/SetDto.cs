namespace KramarDev.FlashcardTrainer.IDAL.Learning.Dto;

public sealed class SetDto
{
    public string Id { get; init; }

    public string SetName { get; init; }

    public DateTime Created { get; init; }

    public DateTime Modified { get; init; }

    public DateTime? LastTrained { get; init; }

    public int TotalCards { get; init; }

    public int LearntCards { get; init; }

    public long UsedCharacters { get; init; }
}
