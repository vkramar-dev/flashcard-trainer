namespace KramarDev.FlashcardTrainer.WebApi.Models;

public sealed class ImportModel
{
    public bool Append { get; init; }

    public CardModel[] Cards { get; init; }
}
