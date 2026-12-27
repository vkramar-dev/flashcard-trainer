namespace KramarDev.FlashcardTrainer.WebApi.Models;

public sealed class CardModel
{
    // Empty for a new card. Ignored by the import, where all cards are new.
    public string Id { get; init; }

    public string Front { get; init; }

    public string Back { get; init; }
}
