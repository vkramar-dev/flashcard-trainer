using System.Text;
using System.Text.Json;
using KramarDev.FlashcardTrainer.IBIZ.Core;
using KramarDev.FlashcardTrainer.WebApi;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace KramarDev.FlashcardTrainer.WebApi.Extensions;

public static class JwtAuthenticationExtensions
{
    public static IServiceCollection AddJwtAuthentication(
        this IServiceCollection services,
        string tokenKey)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = false,
                    ValidateAudience = false,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ClockSkew = AccessTokenDefaults.ClockSkew,
                    IssuerSigningKey = new SymmetricSecurityKey(
                        Encoding.UTF8.GetBytes(tokenKey))
                };

                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = ReadTokenFromCookie,
                    OnTokenValidated = RejectRevokedTokens
                };
            });

        services.AddAuthorization();

        return services;
    }

    private static Task ReadTokenFromCookie(MessageReceivedContext context)
    {
        context.Token = context.Request.Cookies[AccessToken.CookieName];
        return Task.CompletedTask;
    }

    private static Task RejectRevokedTokens(TokenValidatedContext context)
    {
        if (context.SecurityToken is not JsonWebToken jwt ||
            !TryReadRequiredClaims(jwt, out string userId, out long issuedAtUnixSeconds))
        {
            context.Fail("The access token is no longer valid.");
            return Task.CompletedTask;
        }

        IUserTokenRevocationStore revocations = context.HttpContext.RequestServices
            .GetRequiredService<IUserTokenRevocationStore>();
        if (revocations.IsRevoked(userId, issuedAtUnixSeconds))
        {
            context.Fail("The access token is no longer valid.");
            return Task.CompletedTask;
        }

        context.HttpContext.Items[AccessToken.IssuedAtItemKey] = issuedAtUnixSeconds;
        return Task.CompletedTask;
    }

    private static bool TryReadRequiredClaims(
        JsonWebToken jwt,
        out string userId,
        out long issuedAtUnixSeconds)
    {
        userId = null;
        issuedAtUnixSeconds = 0;

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(Base64UrlEncoder.DecodeBytes(jwt.EncodedPayload));
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or JsonException)
        {
            return false;
        }

        using (document)
        {
            if (!document.RootElement.TryGetProperty(AccessTokenDefaults.UserIdClaimType, out JsonElement userIdElement) ||
                userIdElement.ValueKind != JsonValueKind.String)
            {
                return false;
            }

            userId = userIdElement.GetString();
            if (string.IsNullOrWhiteSpace(userId))
            {
                return false;
            }

            return document.RootElement.TryGetProperty("iat", out JsonElement issuedAtElement) &&
                issuedAtElement.ValueKind == JsonValueKind.Number &&
                issuedAtElement.TryGetInt64(out issuedAtUnixSeconds);
        }
    }
}
