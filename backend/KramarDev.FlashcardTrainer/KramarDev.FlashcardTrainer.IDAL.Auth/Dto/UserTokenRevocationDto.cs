namespace KramarDev.FlashcardTrainer.IDAL.Auth.Dto;

public sealed class UserTokenRevocationDto
{
    public string UserId { get; init; }

    public DateTime RevokedAtUtc { get; init; }
}
