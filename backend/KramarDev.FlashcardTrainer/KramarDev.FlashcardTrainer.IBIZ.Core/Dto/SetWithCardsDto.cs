namespace KramarDev.FlashcardTrainer.IBIZ.Core.Dto;

public sealed class SetWithCardsDto
{
    public string Id { get; set; }

    public string Name { get; set; }

    public CardDto[] Cards { get; set; }
}
