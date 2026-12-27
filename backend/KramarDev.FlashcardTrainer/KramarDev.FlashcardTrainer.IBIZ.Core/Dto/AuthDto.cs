namespace KramarDev.FlashcardTrainer.IBIZ.Core.Dto;

public sealed record AuthDto
{
    public string Email { get; init; }

    public string Password { get; init; }
}
