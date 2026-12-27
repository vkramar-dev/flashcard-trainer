namespace KramarDev.FlashcardTrainer.IBIZ.Core;

// A set cannot have two cards with the same front.
public sealed class DuplicateFrontException : Exception
{
    public DuplicateFrontException(string front)
        : base($"A card with the front '{front}' already exists.")
    {
        Front = front;
    }

    public string Front { get; }
}
