namespace KramarDev.FlashcardTrainer.WebApi.Models;

public sealed class SetWithCardsModel
{
    // Empty for a new set.
    public string Id { get; init; }

    public string Name { get; init; }

    public CardModel[] Cards { get; init; }
}
