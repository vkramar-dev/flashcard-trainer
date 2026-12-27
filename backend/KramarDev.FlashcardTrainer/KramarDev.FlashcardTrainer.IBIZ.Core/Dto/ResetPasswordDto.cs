namespace KramarDev.FlashcardTrainer.IBIZ.Core.Dto;

public sealed record ResetPasswordDto
{
    public string Email { get; init; }

    public string Token { get; init; }

    public string NewPassword { get; init; }
}
