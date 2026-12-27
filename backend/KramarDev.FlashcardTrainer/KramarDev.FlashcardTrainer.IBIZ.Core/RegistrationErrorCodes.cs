namespace KramarDev.FlashcardTrainer.IBIZ.Core;

public static class RegistrationErrorCodes
{
    public const string IpBlocked = "IpBlocked";

    public const string EmailAlreadyRegistered = "EmailAlreadyRegistered";

    public const string InvalidCode = "InvalidCode";

    public const string TooManyAttempts = "TooManyAttempts";

    public const string CodeExpired = "CodeExpired";

    public const string CodeRequired = "CodeRequired";

    public const string EmailSendFailed = "EmailSendFailed";

    public const string EmailQuotaReached = "EmailQuotaReached";

    public const string InvalidRegistration = "InvalidRegistration";

    public const string TryAgain = "TryAgain";

    public const string ClientIpMissing = "ClientIpMissing";
}
