namespace KramarDev.FlashcardTrainer.IBIZ.Core.Dto;

public sealed class RegistrationErrorDto
{
    public string Code { get; init; }

    public string Message { get; init; }

    public int? AttemptsRemaining { get; init; }
}
