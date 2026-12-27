namespace KramarDev.FlashcardTrainer.DAL.Auth.Database.Tables;

internal sealed class UserTokenRevocation
{
    public string UserId { get; set; }

    public DateTime RevokedAtUtc { get; set; }
}
