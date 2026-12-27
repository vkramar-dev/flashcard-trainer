namespace KramarDev.FlashcardTrainer.IDAL.Learning;

/// <summary>The transaction was aborted. It is safe to repeat the whole operation.</summary>
public sealed class TransactionConflictException : Exception
{
    public TransactionConflictException()
    {
    }

    public TransactionConflictException(string message) : base(message)
    {
    }

    public TransactionConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
