using KramarDev.FlashcardTrainer.BIZ.Core;
using KramarDev.FlashcardTrainer.IBIZ.Core;
using KramarDev.FlashcardTrainer.IBIZ.Core.Dto;
using Microsoft.Extensions.Logging.Abstractions;

namespace KramarDev.FlashcardTrainer.UnitTests;

// Only credentials that are rejected at once: a valid one must be signed by Google.
public sealed class AuthServiceGoogleSignInTests : IDisposable
{
    private readonly FakeUserManager _users = new();

    public void Dispose()
    {
        _users.Dispose();
    }

    [Fact]
    public async Task SignIn_RejectsMalformedCredential()
    {
        RegistrationOutcomeDto<AuthResponseDto> result = await SignInAsync("client-id");

        Assert.False(result.Succeeded);
        Assert.Equal(GoogleAuthErrorCodes.InvalidGoogleToken, result.Error.Code);
        Assert.Null(_users.User);
    }

    [Fact]
    public async Task SignIn_RequiresGoogleClientId()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => SignInAsync(clientId: null));
    }

    private Task<RegistrationOutcomeDto<AuthResponseDto>> SignInAsync(string clientId)
    {
        UserTokenRevocationStore revocations = new();

        AuthService service = new(
            unitOfWork: null,
            new JwtTokenGenerator(new JwtTokenOptions { TokenKey = new string('k', 64) }, revocations),
            new GoogleAuthOptions { ClientId = clientId },
            new PasswordRecoveryOptions(),
            new EmailOptions(),
            _users,
            revocations,
            resend: null,
            NullLogger<AuthService>.Instance);

        return service.GoogleLoginAsync(
            new GoogleAuthDto { Credential = "not-a-token" }, TestContext.Current.CancellationToken);
    }
}
