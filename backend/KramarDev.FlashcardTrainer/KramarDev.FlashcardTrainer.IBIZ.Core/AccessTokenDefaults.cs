namespace KramarDev.FlashcardTrainer.IBIZ.Core;

// Shared by token generation, token validation and the revocation store:
// a revocation record must outlive every token it can still reject.
public static class AccessTokenDefaults
{
    public const string UserIdClaimType = "uid";

    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(1);

    public static readonly TimeSpan ClockSkew = TimeSpan.FromMinutes(5);
}
