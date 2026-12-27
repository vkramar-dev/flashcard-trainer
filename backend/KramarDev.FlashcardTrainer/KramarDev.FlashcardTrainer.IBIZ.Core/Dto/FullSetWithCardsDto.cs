namespace KramarDev.FlashcardTrainer.IBIZ.Core.Dto;

public sealed record FullSetWithCardsDto : FullSetDto
{
    public CardDto[] Cards { get; set; }
}
