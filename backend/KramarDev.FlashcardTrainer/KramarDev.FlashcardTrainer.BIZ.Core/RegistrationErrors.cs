using Microsoft.AspNetCore.Identity;

namespace KramarDev.FlashcardTrainer.BIZ.Core;

internal static class RegistrationErrors
{
    public static RegistrationErrorDto IpBlocked()
    {
        return Create(
            RegistrationErrorCodes.IpBlocked,
            "Too many registration requests were made. Registration is temporarily blocked for one hour.");
    }

    public static RegistrationErrorDto EmailAlreadyRegistered()
    {
        return Create(
            RegistrationErrorCodes.EmailAlreadyRegistered,
            "An account with this email already exists.");
    }

    public static RegistrationErrorDto InvalidCode(int attemptsRemaining)
    {
        string attempts = attemptsRemaining == 1 ? "attempt" : "attempts";

        return new RegistrationErrorDto
        {
            Code = RegistrationErrorCodes.InvalidCode,
            Message = $"Incorrect code. {attemptsRemaining} {attempts} remaining.",
            AttemptsRemaining = attemptsRemaining
        };
    }

    public static RegistrationErrorDto TooManyAttempts()
    {
        return Create(
            RegistrationErrorCodes.TooManyAttempts,
            "Too many incorrect codes were entered. Request a new code.");
    }

    public static RegistrationErrorDto CodeExpired()
    {
        return Create(
            RegistrationErrorCodes.CodeExpired,
            "This code has expired. Request a new code.");
    }

    public static RegistrationErrorDto CodeRequired()
    {
        return Create(
            RegistrationErrorCodes.CodeRequired,
            "Request a new verification code.");
    }

    public static RegistrationErrorDto EmailQuotaReached()
    {
        return Create(
            RegistrationErrorCodes.EmailQuotaReached,
            "Daily email limit reached. Please try again later.");
    }

    public static RegistrationErrorDto EmailSendFailed()
    {
        return Create(
            RegistrationErrorCodes.EmailSendFailed,
            "Could not send the verification email. Please try again.");
    }

    public static RegistrationErrorDto TryAgain()
    {
        return Create(RegistrationErrorCodes.TryAgain, "Please try again.");
    }

    public static RegistrationErrorDto FromIdentity(IdentityResult result)
    {
        if (result.Errors.Any(error => error.Code is "DuplicateEmail" or "DuplicateUserName"))
        {
            return EmailAlreadyRegistered();
        }

        string message = string.Join(" ", result.Errors.Select(error => error.Description));

        if (string.IsNullOrWhiteSpace(message))
        {
            message = "Could not create the account.";
        }

        return Create(RegistrationErrorCodes.InvalidRegistration, message);
    }

    private static RegistrationErrorDto Create(string code, string message)
    {
        return new RegistrationErrorDto
        {
            Code = code,
            Message = message
        };
    }
}
