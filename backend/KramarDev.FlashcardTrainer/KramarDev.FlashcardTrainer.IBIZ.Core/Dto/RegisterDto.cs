namespace KramarDev.FlashcardTrainer.IBIZ.Core.Dto;

public sealed record RegisterDto
{
    public string Email { get; init; }

    public string Password { get; init; }

    public string Code { get; init; }
}
