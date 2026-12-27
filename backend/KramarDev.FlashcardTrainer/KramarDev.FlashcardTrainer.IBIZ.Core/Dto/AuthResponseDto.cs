namespace KramarDev.FlashcardTrainer.IBIZ.Core.Dto;

public sealed record AuthResponseDto
{
    public string Email { get; set; }

    public string Token { get; set; }
}
