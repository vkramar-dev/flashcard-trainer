namespace KramarDev.FlashcardTrainer.IBIZ.Core.Dto;

public sealed class ImportResultDto
{
    public int Imported { get; set; }

    public FullSetWithCardsDto Set { get; set; }
}
