using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Google.Apis.Auth;
using KramarDev.FlashcardTrainer.IDAL.Auth.Dto;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Resend;

namespace KramarDev.FlashcardTrainer.BIZ.Core;

public sealed class AuthService : IAuthService
{
    private const string GoogleProvider = "Google";

    private const int MaxSendsPerWindow = 5;
    private const int MaxCodeFailures = 3;

    // Resend Free: 100/day. Use rolling 24h counts, reserve 10 for provider timing/edge cases.
    private const int MaxRegistrationEmailsPer24Hours = 70;
    private const int MaxResetEmailsPer24Hours = 20;
    private const int MaxAllEmailsPer24Hours = 90;
    private const int MaxResetEmailsPerAddressPer24Hours = 2;
    private const int MaxResetEmailsPerIpPer24Hours = 5;

    // The limits above need only the last day. The privacy policy names this period.
    private const int RequestRetentionDays = 30;

    // Held during the Resend call so concurrent requests cannot exceed the email quotas.
    // Releasing it before the send would race quota validation against recording the transmission.
    // Lower mail concurrency is intentional: email volume is expected to stay low.
    private const string MailQuotaLock = "mail-quota";

    private static readonly Action<ILogger, Exception> _logPasswordResetEmailFailed =
        LoggerMessage.Define(
            LogLevel.Error,
            new EventId(1, "PasswordResetEmailFailed"),
            "Failed to send a password reset email.");

    private static readonly Action<ILogger, Exception> _logVerificationEmailFailed =
        LoggerMessage.Define(
            LogLevel.Error,
            new EventId(2, "VerificationEmailFailed"),
            "Failed to send a registration verification email.");

    private readonly IAuthUnitOfWork _unitOfWork;
    private readonly IJwtTokenGenerator _tokenService;
    private readonly GoogleAuthOptions _googleAuth;
    private readonly PasswordRecoveryOptions _passwordRecovery;
    private readonly EmailOptions _email;
    private readonly UserManager<IdentityUser> _userManager;
    private readonly UserTokenRevocationStore _revocations;
    private readonly IResend _resend;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        IAuthUnitOfWork unitOfWork,
        IJwtTokenGenerator tokenService,
        GoogleAuthOptions googleAuth,
        PasswordRecoveryOptions passwordRecovery,
        EmailOptions email,
        UserManager<IdentityUser> userManager,
        UserTokenRevocationStore revocations,
        IResend resend,
        ILogger<AuthService> logger)
    {
        _unitOfWork = unitOfWork;
        _tokenService = tokenService;
        _googleAuth = googleAuth;
        _passwordRecovery = passwordRecovery;
        _email = email;
        _userManager = userManager;
        _revocations = revocations;
        _resend = resend;
        _logger = logger;
    }

    public async Task DeleteOldRequestsAsync(CT cancellationToken)
    {
        DateTime now = DateTime.UtcNow;
        DateTime cutoff = now.AddDays(-RequestRetentionDays);

        await _unitOfWork.Users.DeleteRegistrationAttemptsBeforeAsync(cutoff, cancellationToken);
        await _unitOfWork.Users.DeleteExpiredIpAddressBlocksAsync(now, cancellationToken);
        await _unitOfWork.PasswordResetEmails.DeleteSentBeforeAsync(cutoff, cancellationToken);
    }

    public async Task<AuthResponseDto> GetUserAsync(string userName, long authenticatedAtUnixSeconds)
    {
        IdentityUser user = await _userManager.FindByNameAsync(userName);
        if (user == null)
        {
            return null;
        }

        // The new token lives longer, but keeps the time of the real sign-in.
        // Otherwise a token renewed at the moment of a password reset could escape the revocation.
        DateTime authenticatedAt = DateTimeOffset.FromUnixTimeSeconds(authenticatedAtUnixSeconds).UtcDateTime;
        return await CreateAuthResponseAsync(user, authenticatedAt);
    }

    // Non-enumerating response: missing accounts, external-only accounts, throttled requests,
    // and email-send failures all return the same public response.
    public async Task RequestPasswordResetAsync(string email, string ipAddress, CT cancellationToken)
    {
        string recipient = email.Trim();
        string normalizedEmail = _userManager.NormalizeEmail(recipient);
        string emailHash = HashEmail(normalizedEmail);

        await _unitOfWork.BeginTransactionAsync(cancellationToken);

        try
        {
            // Lock order is the same as for registration: IP, email, shared mail quota.
            if (!await _unitOfWork.Locks.TryAcquireLockAsync(IpLockResource(ipAddress), cancellationToken) ||
                !await _unitOfWork.Locks.TryAcquireLockAsync(EmailLockResource(normalizedEmail), cancellationToken) ||
                !await _unitOfWork.Locks.TryAcquireLockAsync(MailQuotaLock, cancellationToken))
            {
                return;
            }

            if (await IsPasswordResetThrottledAsync(emailHash, ipAddress, cancellationToken))
            {
                return;
            }

            IdentityUser user = await _userManager.FindByEmailAsync(recipient);
            if (!await CanResetPasswordAsync(user))
            {
                return;
            }

            await DeleteOldRequestsAsync(cancellationToken);

            string token = await _userManager.GeneratePasswordResetTokenAsync(user);
            string url = BuildPasswordResetUrl(recipient, token);

            try
            {
                await SendPasswordResetEmailAsync(recipient, url, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException ||
                !cancellationToken.IsCancellationRequested)
            {
                _logPasswordResetEmailFailed(_logger, ex);
                return;
            }

            _unitOfWork.PasswordResetEmails.Add(new PasswordResetEmailDto
            {
                EmailHash = emailHash,
                IpAddress = ipAddress,
                SentAt = DateTime.UtcNow
            });
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            await _unitOfWork.CommitAsync(cancellationToken);
        }
        finally
        {
            await _unitOfWork.RollbackAsync(CancellationToken.None);
        }
    }

    public async Task<bool> ResetPasswordAsync(ResetPasswordDto model)
    {
        IdentityUser user = await _userManager.FindByEmailAsync(model.Email.Trim());
        if (!await CanResetPasswordAsync(user))
        {
            return false;
        }

        // The new password and the revocation of older tokens must be atomic.
        await _unitOfWork.BeginTransactionAsync(CancellationToken.None);

        try
        {
            IdentityResult result = await _userManager.ResetPasswordAsync(
                user,
                model.Token,
                model.NewPassword);
            if (!result.Succeeded)
            {
                return false;
            }

            DateTime revokedAt = await UserTokenRevocationStore.PersistRevocationAsync(
                _unitOfWork.TokenRevocations,
                user.Id,
                CancellationToken.None);
            await _unitOfWork.SaveChangesAsync(CancellationToken.None);
            await _unitOfWork.CommitAsync(CancellationToken.None);

            _revocations.RememberCommitted(user.Id, revokedAt);
            return true;
        }
        finally
        {
            await _unitOfWork.RollbackAsync(CancellationToken.None);
        }
    }

    public async Task<AuthResponseDto> LoginAsync(AuthDto login)
    {
        IdentityUser user = await _userManager.FindByNameAsync(login.Email);

        // CheckPasswordAsync does not count failures, so an account is never locked.
        // Repeated attempts are limited by the rate limiter.
        if (user == null ||
            !await _userManager.CheckPasswordAsync(user, login.Password))
        {
            return null;
        }

        return await CreateAuthResponseAsync(user);
    }

    public async Task<RegistrationOutcomeDto<AuthResponseDto>> GoogleLoginAsync(
        GoogleAuthDto googleAuth,
        CT cancellationToken)
    {
        GoogleJsonWebSignature.Payload payload =
            await ValidateGoogleCredentialAsync(googleAuth.Credential);

        if (payload == null)
        {
            return GoogleFailure(
                GoogleAuthErrorCodes.InvalidGoogleToken,
                "The Google sign-in token is invalid or has expired.");
        }

        IdentityUser user = await _userManager.FindByLoginAsync(GoogleProvider, payload.Subject);
        if (user != null)
        {
            return RegistrationOutcomeDto<AuthResponseDto>.Success(
                await CreateAuthResponseAsync(user));
        }

        string email = payload.Email.Trim();
        string normalizedEmail = _userManager.NormalizeEmail(email);

        // Identity user, external login, and role must be atomic.
        // The email lock is shared with the email/password registration.
        await _unitOfWork.BeginTransactionAsync(cancellationToken);

        try
        {
            if (!await _unitOfWork.Locks.TryAcquireLockAsync(
                EmailLockResource(normalizedEmail),
                cancellationToken))
            {
                return GoogleFailure(GoogleAuthErrorCodes.TryAgain, "Please try again.");
            }

            // Recheck inside the lock to handle two concurrent first-time sign-ins.
            user = await _userManager.FindByLoginAsync(GoogleProvider, payload.Subject);
            if (user != null)
            {
                return RegistrationOutcomeDto<AuthResponseDto>.Success(
                    await CreateAuthResponseAsync(user));
            }

            // The same email is not enough to open an existing account with Google.
            // Its owner signs in with the password.
            if (await _userManager.FindByEmailAsync(email) != null)
            {
                return GoogleFailure(
                    GoogleAuthErrorCodes.EmailAlreadyRegistered,
                    "This email is already registered. Sign in with your password.");
            }

            user = new IdentityUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true
            };

            IdentityResult result = await _userManager.CreateAsync(user);
            if (!result.Succeeded)
            {
                return GoogleIdentityFailure(result);
            }

            result = await _userManager.AddLoginAsync(
                user,
                new UserLoginInfo(GoogleProvider, payload.Subject, GoogleProvider));
            if (!result.Succeeded)
            {
                return GoogleIdentityFailure(result);
            }

            result = await _userManager.AddToRoleAsync(user, RoleNames.User);
            if (!result.Succeeded)
            {
                return GoogleIdentityFailure(result);
            }

            await _unitOfWork.SaveChangesAsync(cancellationToken);
            AuthResponseDto response = await CreateAuthResponseAsync(user);
            await _unitOfWork.CommitAsync(cancellationToken);

            return RegistrationOutcomeDto<AuthResponseDto>.Success(response);
        }
        finally
        {
            await _unitOfWork.RollbackAsync(CancellationToken.None);
        }
    }

    public async Task<RegistrationOutcomeDto<SendRegistrationCodeResponseDto>> SendRegistrationCodeAsync(
        string email,
        string ipAddress,
        CT cancellationToken)
    {
        string recipient = email.Trim();
        string normalizedEmail = _userManager.NormalizeEmail(recipient);

        await _unitOfWork.BeginTransactionAsync(cancellationToken);

        try
        {
            // Serialize send/resend for this IP and this email so overlapping
            // requests cannot both pass the send limit or issue two active codes.
            if (!await _unitOfWork.Locks.TryAcquireLockAsync(IpLockResource(ipAddress), cancellationToken) ||
                !await _unitOfWork.Locks.TryAcquireLockAsync(EmailLockResource(normalizedEmail), cancellationToken))
            {
                return SendCodeFailure(RegistrationErrors.TryAgain());
            }

            DateTime now = DateTime.UtcNow;

            if (await _unitOfWork.Users.IsIpAddressBlockedAsync(ipAddress, now, cancellationToken))
            {
                return SendCodeFailure(RegistrationErrors.IpBlocked());
            }

            int sends = await _unitOfWork.Users.CountRegistrationEmailsByIpAddressSinceAsync(
                ipAddress,
                now.AddHours(-1),
                cancellationToken);

            if (sends >= MaxSendsPerWindow)
            {
                _unitOfWork.Users.BlockIpAddress(ipAddress, now.AddHours(1));
                await _unitOfWork.SaveChangesAsync(cancellationToken);
                await _unitOfWork.CommitAsync(cancellationToken);

                return SendCodeFailure(RegistrationErrors.IpBlocked());
            }

            if (await _userManager.FindByEmailAsync(recipient) != null)
            {
                return SendCodeFailure(RegistrationErrors.EmailAlreadyRegistered());
            }

            // Serialize all outgoing mail across registration and password recovery.
            if (!await _unitOfWork.Locks.TryAcquireLockAsync(MailQuotaLock, cancellationToken))
            {
                return SendCodeFailure(RegistrationErrors.TryAgain());
            }

            if (await IsRegistrationEmailQuotaReachedAsync(now, cancellationToken))
            {
                return SendCodeFailure(RegistrationErrors.EmailQuotaReached());
            }

            await DeleteOldRequestsAsync(cancellationToken);

            string code = GenerateCode();

            try
            {
                await SendVerificationEmailAsync(recipient, code, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException ||
                !cancellationToken.IsCancellationRequested)
            {
                _logVerificationEmailFailed(_logger, ex);
                return SendCodeFailure(RegistrationErrors.EmailSendFailed());
            }

            DateTime createdAt = DateTime.UtcNow;
            DateTime expiresAt = createdAt.AddMinutes(5);

            _unitOfWork.Users.AddRegistrationAttempt(new RegistrationAttemptDto
            {
                Email = normalizedEmail,
                Code = code,
                IpAddress = ipAddress,
                FailCount = 0,
                CreatedAt = createdAt,
                CodeExpAt = expiresAt,
                IsCompleted = false
            });
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            await _unitOfWork.CommitAsync(cancellationToken);

            return RegistrationOutcomeDto<SendRegistrationCodeResponseDto>.Success(
                new SendRegistrationCodeResponseDto { CodeExpAt = expiresAt });
        }
        finally
        {
            await _unitOfWork.RollbackAsync(CancellationToken.None);
        }
    }

    public async Task<RegistrationOutcomeDto<AuthResponseDto>> RegisterAsync(
        RegisterDto registerDto,
        CT cancellationToken)
    {
        string email = registerDto.Email.Trim();
        string normalizedEmail = _userManager.NormalizeEmail(email);
        string code = registerDto.Code.Trim();

        // Identity user, role, and completed attempt must be atomic.
        await _unitOfWork.BeginTransactionAsync(cancellationToken);

        try
        {
            if (!await _unitOfWork.Locks.TryAcquireLockAsync(
                EmailLockResource(normalizedEmail),
                cancellationToken))
            {
                return RegistrationFailure(RegistrationErrors.TryAgain());
            }

            if (await _userManager.FindByEmailAsync(email) != null)
            {
                return RegistrationFailure(RegistrationErrors.EmailAlreadyRegistered());
            }

            RegistrationAttemptDto attempt =
                await _unitOfWork.Users.LockNewestRegistrationAttemptAsync(
                    normalizedEmail,
                    cancellationToken);

            if (attempt == null || attempt.IsCompleted)
            {
                return RegistrationFailure(RegistrationErrors.CodeRequired());
            }

            if (attempt.FailCount >= MaxCodeFailures)
            {
                return RegistrationFailure(RegistrationErrors.TooManyAttempts());
            }

            if (attempt.CodeExpAt <= DateTime.UtcNow)
            {
                return RegistrationFailure(RegistrationErrors.CodeExpired());
            }

            if (!string.Equals(attempt.Code.Trim(), code, StringComparison.Ordinal))
            {
                attempt.FailCount++;
                await _unitOfWork.Users.UpdateRegistrationAttemptAsync(attempt, cancellationToken);
                await _unitOfWork.SaveChangesAsync(cancellationToken);
                await _unitOfWork.CommitAsync(cancellationToken);

                return RegistrationFailure(attempt.FailCount >= MaxCodeFailures
                    ? RegistrationErrors.TooManyAttempts()
                    : RegistrationErrors.InvalidCode(MaxCodeFailures - attempt.FailCount));
            }

            IdentityUser user = new()
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true
            };

            IdentityResult result = await _userManager.CreateAsync(user, registerDto.Password);
            if (!result.Succeeded)
            {
                return RegistrationFailure(RegistrationErrors.FromIdentity(result));
            }

            result = await _userManager.AddToRoleAsync(user, RoleNames.User);
            if (!result.Succeeded)
            {
                return RegistrationFailure(RegistrationErrors.FromIdentity(result));
            }

            attempt.IsCompleted = true;
            await _unitOfWork.Users.UpdateRegistrationAttemptAsync(attempt, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            AuthResponseDto response = await CreateAuthResponseAsync(user);
            await _unitOfWork.CommitAsync(cancellationToken);

            return RegistrationOutcomeDto<AuthResponseDto>.Success(response);
        }
        finally
        {
            await _unitOfWork.RollbackAsync(CancellationToken.None);
        }
    }

    private async Task<GoogleJsonWebSignature.Payload> ValidateGoogleCredentialAsync(
        string credential)
    {
        if (string.IsNullOrWhiteSpace(_googleAuth.ClientId))
        {
            throw new InvalidOperationException("GoogleAuth:FC_ClientId is not configured.");
        }

        try
        {
            GoogleJsonWebSignature.Payload payload =
                await GoogleJsonWebSignature.ValidateAsync(
                    credential,
                    new GoogleJsonWebSignature.ValidationSettings
                    {
                        Audience = [_googleAuth.ClientId]
                    });

            if (!payload.EmailVerified ||
                string.IsNullOrWhiteSpace(payload.Subject) ||
                string.IsNullOrWhiteSpace(payload.Email) ||
                payload.Email.Length > 256)
            {
                return null;
            }

            return payload;
        }
        catch (InvalidJwtException)
        {
            return null;
        }
    }

    private static RegistrationOutcomeDto<AuthResponseDto> GoogleFailure(string code, string message)
    {
        return RegistrationOutcomeDto<AuthResponseDto>.Failure(
            new RegistrationErrorDto
            {
                Code = code,
                Message = message
            });
    }

    private static RegistrationOutcomeDto<AuthResponseDto> GoogleIdentityFailure(IdentityResult result)
    {
        if (result.Errors.Any(error => error.Code is "DuplicateEmail" or "DuplicateUserName"))
        {
            return GoogleFailure(
                GoogleAuthErrorCodes.EmailAlreadyRegistered,
                "An account with this email already exists.");
        }

        // Avoid leaking user identifiers or Identity internals in the HTTP response.
        return GoogleFailure(
            GoogleAuthErrorCodes.CouldNotCreateAccount,
            "Could not create or link the Google account.");
    }

    private static RegistrationOutcomeDto<SendRegistrationCodeResponseDto> SendCodeFailure(
        RegistrationErrorDto error)
    {
        return RegistrationOutcomeDto<SendRegistrationCodeResponseDto>.Failure(error);
    }

    private static RegistrationOutcomeDto<AuthResponseDto> RegistrationFailure(
        RegistrationErrorDto error)
    {
        return RegistrationOutcomeDto<AuthResponseDto>.Failure(error);
    }

    private async Task<bool> IsRegistrationEmailQuotaReachedAsync(
        DateTime now,
        CT cancellationToken)
    {
        DateTime dayAgo = now.AddHours(-24);

        int registrationCount = await _unitOfWork.Users.CountRegistrationEmailsSinceAsync(
            dayAgo,
            cancellationToken);
        int resetCount = await _unitOfWork.PasswordResetEmails.CountSinceAsync(
            dayAgo,
            cancellationToken);

        return registrationCount >= MaxRegistrationEmailsPer24Hours ||
            registrationCount + resetCount >= MaxAllEmailsPer24Hours;
    }

    private async Task<bool> IsPasswordResetThrottledAsync(
        string emailHash,
        string ipAddress,
        CT cancellationToken)
    {
        DateTime now = DateTime.UtcNow;
        DateTime dayAgo = now.AddHours(-24);
        IPasswordResetEmailRepository emails = _unitOfWork.PasswordResetEmails;

        int resetCount = await emails.CountSinceAsync(dayAgo, cancellationToken);

        return resetCount >= MaxResetEmailsPer24Hours ||
            await emails.CountByEmailHashSinceAsync(emailHash, dayAgo, cancellationToken) >= MaxResetEmailsPerAddressPer24Hours ||
            await emails.CountByIpAddressSinceAsync(ipAddress, dayAgo, cancellationToken) >= MaxResetEmailsPerIpPer24Hours ||
            await emails.CountByEmailHashSinceAsync(emailHash, now.AddMinutes(-15), cancellationToken) > 0 ||
            await _unitOfWork.Users.CountRegistrationEmailsSinceAsync(dayAgo, cancellationToken) + resetCount >= MaxAllEmailsPer24Hours;
    }

    private async Task<bool> CanResetPasswordAsync(IdentityUser user)
    {
        return user != null &&
            user.EmailConfirmed &&
            await _userManager.HasPasswordAsync(user);
    }

    private string BuildPasswordResetUrl(string email, string token)
    {
        string siteUrl = _passwordRecovery.FrontendBaseUrl;

        if (!Uri.TryCreate(siteUrl, UriKind.Absolute, out Uri baseUrl) ||
            (baseUrl.Scheme != Uri.UriSchemeHttps &&
             !(baseUrl.Scheme == Uri.UriSchemeHttp && baseUrl.IsLoopback)) ||
            baseUrl.AbsolutePath != "/" ||
            !string.IsNullOrEmpty(baseUrl.Query) ||
            !string.IsNullOrEmpty(baseUrl.Fragment))
        {
            throw new InvalidOperationException(
                "PasswordRecovery:FrontendBaseUrl must be an HTTPS origin (HTTP allowed for localhost only).");
        }

        // URL fragment is never sent to the static site host or included in HTTP Referer.
        return $"{siteUrl.TrimEnd('/')}/#reset-password?email={Uri.EscapeDataString(email)}&token={Uri.EscapeDataString(token)}";
    }

    private Task SendPasswordResetEmailAsync(string recipient, string url, CT cancellationToken)
    {
        string escapedUrl = HtmlEncoder.Default.Encode(url);

        return SendEmailAsync(
            recipient,
            "Reset your Flashcard Trainer password",
            $"<p>To set a new password, <a href=\"{escapedUrl}\">click here</a>.</p>" +
            "<p>This link expires in one hour. If you didn't request this, ignore this email.</p>",
            cancellationToken);
    }

    private Task SendVerificationEmailAsync(string recipient, string code, CT cancellationToken)
    {
        return SendEmailAsync(
            recipient,
            "Your Flashcard Trainer verification code",
            "<p>Your verification code is:</p>" +
            $"<p><strong>{code}</strong></p>" +
            "<p>The code expires in 5 minutes.</p>" +
            "<p>If you didn't create an account, you can ignore this email.</p>",
            cancellationToken);
    }

    private async Task SendEmailAsync(
        string recipient,
        string subject,
        string htmlBody,
        CT cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_email.FromEmail) || string.IsNullOrWhiteSpace(_email.FromName))
        {
            throw new InvalidOperationException("Resend from-address settings are missing.");
        }

        EmailMessage message = new()
        {
            From = $"{_email.FromName} <{_email.FromEmail}>",
            Subject = subject,
            HtmlBody = htmlBody
        };
        message.To.Add(recipient);
        await _resend.EmailSendAsync(message, cancellationToken);
    }

    // Three digits are enough: a code expires in five minutes and allows only three wrong attempts.
    // Two numbers with unpleasant associations are skipped.
    private static string GenerateCode()
    {
        while (true)
        {
            string code = RandomNumberGenerator.GetInt32(1000)
                .ToString("D3", CultureInfo.InvariantCulture);

            if (code is not ("666" or "911"))
            {
                return code;
            }
        }
    }

    private static string HashEmail(string normalizedEmail)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalizedEmail)));
    }

    private static string IpLockResource(string ipAddress)
    {
        return "reg-ip:" + ipAddress;
    }

    private static string EmailLockResource(string normalizedEmail)
    {
        return "reg-email:" + HashEmail(normalizedEmail);
    }

    private async Task<AuthResponseDto> CreateAuthResponseAsync(
        IdentityUser user,
        DateTime? authenticatedAtUtc = null)
    {
        IList<string> roles = await _userManager.GetRolesAsync(user);
        return await CreateAuthResponseAsync(
            user.Id,
            user.UserName,
            user.Email,
            [.. roles],
            authenticatedAtUtc);
    }

    private async Task<AuthResponseDto> CreateAuthResponseAsync(
        string userId,
        string userName,
        string email,
        string[] roles,
        DateTime? authenticatedAtUtc)
    {
        return new AuthResponseDto
        {
            Email = email,
            Token = await _tokenService.GenerateTokenAsync(
                userId,
                userName,
                email,
                roles,
                authenticatedAtUtc)
        };
    }
}
