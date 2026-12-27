using System.IdentityModel.Tokens.Jwt;
using KramarDev.FlashcardTrainer.BIZ.Core;
using Microsoft.IdentityModel.Tokens;

namespace KramarDev.FlashcardTrainer.UnitTests;

public class JwtTokenGeneratorTests
{
    private const string UserId = "user-1";

    [Fact]
    public async Task GenerateTokenAsync_NewSignInRightAfterRevocationIsAccepted()
    {
        UserTokenRevocationStore revocations = new();
        // Ahead of the clock, so the test does not depend on where in the second it runs.
        DateTime revokedAt = DateTime.UtcNow.AddSeconds(5);
        revocations.RememberCommitted(UserId, revokedAt);

        long issuedAt = await GenerateAndReadIssuedAtAsync(revocations, authenticatedAtUtc: null);

        Assert.False(revocations.IsRevoked(UserId, issuedAt));
    }

    [Fact]
    public async Task GenerateTokenAsync_ReplacementTokenKeepsOriginalAuthenticationTime()
    {
        UserTokenRevocationStore revocations = new();
        DateTime revokedAt = DateTime.UtcNow;
        DateTime authenticatedAt = revokedAt.AddMinutes(-10);
        revocations.RememberCommitted(UserId, revokedAt);

        long issuedAt = await GenerateAndReadIssuedAtAsync(revocations, authenticatedAt);

        Assert.Equal(EpochTime.GetIntDate(authenticatedAt), issuedAt);
        Assert.True(revocations.IsRevoked(UserId, issuedAt));
    }

    private static async Task<long> GenerateAndReadIssuedAtAsync(
        UserTokenRevocationStore revocations,
        DateTime? authenticatedAtUtc)
    {
        JwtTokenOptions options = new() { TokenKey = new string('k', 64) };
        JwtTokenGenerator generator = new(options, revocations);

        string token = await generator.GenerateTokenAsync(
            UserId,
            "user@example.com",
            "user@example.com",
            [],
            authenticatedAtUtc);

        JwtSecurityToken jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);
        return EpochTime.GetIntDate(jwt.IssuedAt);
    }
}
