namespace KramarDev.FlashcardTrainer.IBIZ.Core.Dto;

public sealed class ExportDataDto
{
    public string Name { get; set; }

    public ExportCardDto[] Cards { get; set; }
}
