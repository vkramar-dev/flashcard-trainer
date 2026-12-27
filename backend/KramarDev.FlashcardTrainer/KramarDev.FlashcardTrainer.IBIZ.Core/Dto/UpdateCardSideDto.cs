namespace KramarDev.FlashcardTrainer.IBIZ.Core.Dto;

public sealed class UpdateCardSideDto
{
    public required bool IsFrontSide { get; init; }

    public required string Text { get; init; }
}
