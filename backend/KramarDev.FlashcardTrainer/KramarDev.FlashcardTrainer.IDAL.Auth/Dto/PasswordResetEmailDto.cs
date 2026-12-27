namespace KramarDev.FlashcardTrainer.IDAL.Auth.Dto;

public sealed class PasswordResetEmailDto
{
    public string EmailHash { get; init; }

    public string IpAddress { get; init; }

    public DateTime SentAt { get; init; }
}
