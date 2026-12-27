using System.ComponentModel.DataAnnotations;
using KramarDev.FlashcardTrainer.IBIZ.Core;
using KramarDev.FlashcardTrainer.IBIZ.Core.Dto;
using KramarDev.FlashcardTrainer.WebApi;
using KramarDev.FlashcardTrainer.WebApi.Extensions;
using KramarDev.FlashcardTrainer.WebApi.Models;
using Microsoft.AspNetCore.Mvc;

namespace KramarDev.FlashcardTrainer.WebApi.Endpoints;

public static class AuthEndpoints
{
    public static void MapAuthEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder group = endpoints
            .MapGroup("/api/auth")
            .WithTags("Auth");

        group.MapPost("/login", LoginAsync)
            .RequireRateLimiting(Constants.RateLimiterName)
            .WithMetadata(new RequestSizeLimitAttribute(4 * 1024));

        group.MapPost("/google", GoogleLoginAsync)
            .RequireRateLimiting(Constants.RateLimiterName)
            .WithMetadata(new RequestSizeLimitAttribute(16 * 1024));

        group.MapPost("/forgot-password", ForgotPasswordAsync)
            .RequireRateLimiting(Constants.RateLimiterName)
            .WithMetadata(new RequestSizeLimitAttribute(4 * 1024));

        group.MapPost("/reset-password", ResetPasswordAsync)
            .RequireRateLimiting(Constants.RateLimiterName)
            .WithMetadata(new RequestSizeLimitAttribute(8 * 1024));

        group.MapPost("/register/send-code", SendRegistrationCodeAsync)
            .RequireRateLimiting(Constants.RateLimiterName)
            .WithMetadata(new RequestSizeLimitAttribute(4 * 1024));

        group.MapPost("/register", RegisterAsync)
            .RequireRateLimiting(Constants.RateLimiterName)
            .WithMetadata(new RequestSizeLimitAttribute(4 * 1024));

        group.MapGet("/me", GetMeAsync)
            .RequireAuthorization();

        group.MapDelete("/me", DeleteMeAsync)
            .RequireAuthorization();

        // Without authorization, another site could sign the user out.
        group.MapPost("/logout", Logout)
            .RequireAuthorization();
    }

    private static async Task<IResult> LoginAsync(
        AuthModel login,
        HttpContext context,
        IAuthService authService)
    {
        if (login == null ||
            string.IsNullOrWhiteSpace(login.Email) ||
            string.IsNullOrWhiteSpace(login.Password))
        {
            return Results.BadRequest();
        }

        AuthResponseDto user = await authService.LoginAsync(ToDto(login));

        if (user == null)
        {
            return Results.Unauthorized();
        }

        return SignedIn(context, user);
    }

    private static async Task<IResult> GoogleLoginAsync(
        GoogleAuthModel googleAuth,
        HttpContext context,
        IAuthService authService,
        CancellationToken cancellationToken)
    {
        if (googleAuth == null || string.IsNullOrWhiteSpace(googleAuth.Credential))
        {
            return Results.BadRequest();
        }

        RegistrationOutcomeDto<AuthResponseDto> result =
            await authService.GoogleLoginAsync(ToDto(googleAuth), cancellationToken);

        if (!result.Succeeded)
        {
            return GoogleFailure(result.Error);
        }

        return SignedIn(context, result.Value);
    }

    // Always respond identically for unknown emails, Google-only users, and rate-limited requests.
    private static async Task<IResult> ForgotPasswordAsync(
        ForgotPasswordModel model,
        HttpContext context,
        IAuthService authService,
        CancellationToken cancellationToken)
    {
        if (model == null || string.IsNullOrWhiteSpace(model.Email))
        {
            return Results.BadRequest();
        }

        string ipAddress = context.IpAddress;
        if (ipAddress != null)
        {
            await authService.RequestPasswordResetAsync(model.Email, ipAddress, cancellationToken);
        }

        return Results.Ok();
    }

    private static async Task<IResult> ResetPasswordAsync(
        ResetPasswordModel model,
        IAuthService authService)
    {
        // Identity checks only the minimum password length.
        if (model == null ||
            string.IsNullOrWhiteSpace(model.Email) ||
            string.IsNullOrWhiteSpace(model.Token) ||
            string.IsNullOrWhiteSpace(model.NewPassword) ||
            model.NewPassword.Length > ModelConstraints.PasswordMaxLength)
        {
            return Results.BadRequest();
        }

        if (!await authService.ResetPasswordAsync(ToDto(model)))
        {
            return Results.BadRequest(new RegistrationErrorResponse
            {
                Code = "InvalidResetLink",
                Message = "The password reset link is invalid or expired, or the new password does not meet the requirements."
            });
        }

        return Results.Ok();
    }

    private static async Task<IResult> SendRegistrationCodeAsync(
        SendRegistrationCodeModel model,
        HttpContext context,
        IAuthService authService,
        CancellationToken cancellationToken)
    {
        if (!IsValid(model))
        {
            return Results.BadRequest();
        }

        string ipAddress = context.IpAddress;
        if (ipAddress == null)
        {
            return RegistrationFailure(new RegistrationErrorDto
            {
                Code = RegistrationErrorCodes.ClientIpMissing,
                Message = "Could not determine the client address."
            });
        }

        RegistrationOutcomeDto<SendRegistrationCodeResponseDto> result =
            await authService.SendRegistrationCodeAsync(model.Email, ipAddress, cancellationToken);

        if (!result.Succeeded)
        {
            return RegistrationFailure(result.Error);
        }

        return Results.Ok(new SendRegistrationCodeResponse
        {
            CodeExpAt = result.Value.CodeExpAt
        });
    }

    private static async Task<IResult> RegisterAsync(
        RegisterModel register,
        HttpContext context,
        IAuthService authService,
        ILogClient logger,
        CancellationToken cancellationToken)
    {
        if (!IsValid(register))
        {
            return Results.BadRequest();
        }

        _ = logger.LogAspNetInfoAsync($"Register: {register.Email}", Severity.Low, SourceType.Backend);

        RegistrationOutcomeDto<AuthResponseDto> result =
            await authService.RegisterAsync(ToDto(register), cancellationToken);

        if (!result.Succeeded)
        {
            return RegistrationFailure(result.Error);
        }

        return SignedIn(context, result.Value);
    }

    // Also renews the access token, so a user who comes back every day stays signed in.
    private static async Task<IResult> GetMeAsync(
        HttpContext context,
        IAuthService authService)
    {
        if (context.Items[AccessToken.IssuedAtItemKey] is not long authenticatedAtUnixSeconds)
        {
            return Results.Unauthorized();
        }

        AuthResponseDto user = await authService.GetUserAsync(
            context.UserName,
            authenticatedAtUnixSeconds);

        if (user == null)
        {
            return Results.Unauthorized();
        }

        return SignedIn(context, user);
    }

    // The user has confirmed the deletion. It must not stop halfway when the page is closed.
    private static async Task<IResult> DeleteMeAsync(
        HttpContext context,
        IAccountService accountService)
    {
        await accountService.DeleteAsync(context.UserName, CancellationToken.None);
        AccessToken.DeleteCookie(context.Response);
        return Results.NoContent();
    }

    private static IResult Logout(HttpContext context)
    {
        AccessToken.DeleteCookie(context.Response);
        return Results.NoContent();
    }

    private static IResult SignedIn(HttpContext context, AuthResponseDto user)
    {
        AccessToken.SetCookie(context.Response, user.Token);
        return Results.Ok(new AuthResponseModel { Email = user.Email });
    }

    private static IResult GoogleFailure(RegistrationErrorDto error)
    {
        int status = error.Code switch
        {
            GoogleAuthErrorCodes.InvalidGoogleToken => StatusCodes.Status401Unauthorized,
            GoogleAuthErrorCodes.EmailAlreadyRegistered => StatusCodes.Status409Conflict,
            GoogleAuthErrorCodes.TryAgain => StatusCodes.Status503ServiceUnavailable,
            _ => StatusCodes.Status400BadRequest
        };

        return Results.Json(
            new RegistrationErrorResponse
            {
                Code = error.Code,
                Message = error.Message
            },
            statusCode: status);
    }

    private static IResult RegistrationFailure(RegistrationErrorDto error)
    {
        int status = error.Code switch
        {
            RegistrationErrorCodes.IpBlocked => StatusCodes.Status429TooManyRequests,
            RegistrationErrorCodes.EmailQuotaReached => StatusCodes.Status429TooManyRequests,
            RegistrationErrorCodes.EmailSendFailed => StatusCodes.Status503ServiceUnavailable,
            RegistrationErrorCodes.TryAgain => StatusCodes.Status503ServiceUnavailable,
            _ => StatusCodes.Status400BadRequest
        };

        return Results.Json(
            new RegistrationErrorResponse
            {
                Code = error.Code,
                Message = error.Message,
                AttemptsRemaining = error.AttemptsRemaining
            },
            statusCode: status);
    }

    // Model attributes are not enforced by the endpoints. An invalid registration must be rejected
    // before it sends an email or uses up one of the code attempts.
    private static bool IsValid(object model)
    {
        return model != null &&
            Validator.TryValidateObject(
                model,
                new ValidationContext(model),
                validationResults: null,
                validateAllProperties: true);
    }

    private static AuthDto ToDto(AuthModel login)
    {
        return new AuthDto
        {
            Email = login.Email,
            Password = login.Password
        };
    }

    private static GoogleAuthDto ToDto(GoogleAuthModel googleAuth)
    {
        return new GoogleAuthDto
        {
            Credential = googleAuth.Credential
        };
    }

    private static ResetPasswordDto ToDto(ResetPasswordModel model)
    {
        return new ResetPasswordDto
        {
            Email = model.Email,
            Token = model.Token,
            NewPassword = model.NewPassword
        };
    }

    private static RegisterDto ToDto(RegisterModel register)
    {
        return new RegisterDto
        {
            Email = register.Email,
            Password = register.Password,
            Code = register.Code
        };
    }
}
