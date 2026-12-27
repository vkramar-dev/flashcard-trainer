using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace KramarDev.FlashcardTrainer.BIZ.Core;

public sealed class JwtTokenGenerator : IJwtTokenGenerator
{
    private readonly JwtTokenOptions _options;
    private readonly UserTokenRevocationStore _revocations;

    public JwtTokenGenerator(JwtTokenOptions options, UserTokenRevocationStore revocations)
    {
        _options = options;
        _revocations = revocations;
    }

    public Task<string> GenerateTokenAsync(
        string userId,
        string userName,
        string email,
        string[] roles,
        DateTime? authenticatedAtUtc = null)
    {
        if (string.IsNullOrEmpty(userName))
        {
            throw new InvalidOperationException("UserName is missing.");
        }

        if (string.IsNullOrEmpty(email))
        {
            throw new InvalidOperationException("Email is missing.");
        }

        if (string.IsNullOrEmpty(userId))
        {
            throw new InvalidOperationException("User id is missing.");
        }

        string tokenKey = _options.TokenKey
            ?? throw new InvalidOperationException("JWT token key is missing.");

        List<Claim> claims =
        [
            new(ClaimTypes.NameIdentifier, userName),
            new(ClaimTypes.Name, userName),
            new(ClaimTypes.Email, email),
            new(AccessTokenDefaults.UserIdClaimType, userId)
        ];

        if (roles != null)
        {
            foreach (string role in roles)
            {
                claims.Add(new Claim(ClaimTypes.Role, role));
            }
        }

        SymmetricSecurityKey key = new(Encoding.UTF8.GetBytes(tokenKey));
        SigningCredentials credentials = new(key, SecurityAlgorithms.HmacSha512);
        DateTime issuedAt = authenticatedAtUtc.HasValue
            ? AsUtc(authenticatedAtUtc.Value)
            : _revocations.IssuedAtUtc(userId, DateTime.UtcNow);

        JwtSecurityToken token = new(
            issuer: null,
            audience: null,
            claims: claims,
            expires: DateTime.UtcNow.Add(AccessTokenDefaults.Lifetime),
            signingCredentials: credentials);
        token.Payload[JwtRegisteredClaimNames.Iat] = EpochTime.GetIntDate(issuedAt);

        JwtSecurityTokenHandler handler = new();
        return Task.FromResult(handler.WriteToken(token));
    }

    private static DateTime AsUtc(DateTime value)
    {
        return value.Kind == DateTimeKind.Utc
            ? value
            : DateTime.SpecifyKind(value, DateTimeKind.Utc);
    }
}
