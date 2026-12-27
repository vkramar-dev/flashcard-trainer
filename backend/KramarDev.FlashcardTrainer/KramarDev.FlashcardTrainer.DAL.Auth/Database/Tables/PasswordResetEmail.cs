namespace KramarDev.FlashcardTrainer.DAL.Auth.Database.Tables;

// Stores only delivery metadata for rate limiting; no passwords, reset tokens, or raw emails.
internal sealed class PasswordResetEmail
{
    public int Id { get; set; }
    public string EmailHash { get; set; }
    public string IpAddress { get; set; }
    public DateTime SentAt { get; set; }
}
