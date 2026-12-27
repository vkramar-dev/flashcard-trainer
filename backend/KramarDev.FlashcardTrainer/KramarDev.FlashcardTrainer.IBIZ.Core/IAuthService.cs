namespace KramarDev.FlashcardTrainer.IBIZ.Core;

public interface IAuthService
{
    // Deletes old records of registration and password reset requests. New requests do it too,
    // the call at startup is for a site that gets none for a long time.
    Task DeleteOldRequestsAsync(CT cancellationToken);

    Task<AuthResponseDto> GetUserAsync(string userName, long authenticatedAtUnixSeconds);

    Task RequestPasswordResetAsync(string email, string ipAddress, CT cancellationToken);

    Task<bool> ResetPasswordAsync(ResetPasswordDto model);

    Task<AuthResponseDto> LoginAsync(AuthDto login);

    Task<RegistrationOutcomeDto<AuthResponseDto>> GoogleLoginAsync(
        GoogleAuthDto googleAuth,
        CT cancellationToken);

    Task<RegistrationOutcomeDto<SendRegistrationCodeResponseDto>> SendRegistrationCodeAsync(
        string email,
        string ipAddress,
        CT cancellationToken);

    Task<RegistrationOutcomeDto<AuthResponseDto>> RegisterAsync(
        RegisterDto registerDto,
        CT cancellationToken);
}
