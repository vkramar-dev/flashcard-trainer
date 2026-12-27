namespace KramarDev.FlashcardTrainer.IBIZ.Core.Dto;

public sealed class FullCardDto : CardDto
{
    public int UnknownCount { get; set; }

    public int ShownCount { get; set; }
}
