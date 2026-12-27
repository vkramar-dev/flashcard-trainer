namespace KramarDev.FlashcardTrainer.IBIZ.Core;

// The requested data does not exist or belongs to another user.
// KeyNotFoundException is not used for this: libraries throw it too, and a bug would look like a 404.
public sealed class NotFoundException : Exception
{
    public NotFoundException(string code, string message)
        : base(message)
    {
        Code = code;
    }

    // One of LearningErrorCodes.
    public string Code { get; }
}
