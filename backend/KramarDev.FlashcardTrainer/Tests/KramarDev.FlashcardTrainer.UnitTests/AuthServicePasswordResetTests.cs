using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KramarDev.FlashcardTrainer.BIZ.Core;
using KramarDev.FlashcardTrainer.IBIZ.Core.Dto;
using KramarDev.FlashcardTrainer.IDAL.Auth.Dto;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using Resend;

namespace KramarDev.FlashcardTrainer.UnitTests;

public sealed class AuthServicePasswordResetTests : IDisposable
{
    private const string Email = "user@example.com";
    private const string IpAddress = "203.0.113.1";
    private const string OtherIpAddress = "203.0.113.2";

    private readonly FakeAuthUnitOfWork _unitOfWork = new();
    private readonly UserTokenRevocationStore _revocations = new();
    private readonly FakeResendHandler _resend = new();
    private readonly HttpClient _http;
    private readonly FakeUserManager _users;

    public AuthServicePasswordResetTests()
    {
        _http = new HttpClient(_resend);
        _users = new FakeUserManager
        {
            User = new IdentityUser { Id = "user-1", UserName = Email, Email = Email, EmailConfirmed = true }
        };
        _resend.OnSend = () => _unitOfWork.Events.Add("send");
    }

    public void Dispose()
    {
        _users.Dispose();
        _http.Dispose();
        _resend.Dispose();
    }

    [Fact]
    public async Task RequestPasswordReset_SendsLinkWhileHoldingLocksThenRecordsIt()
    {
        await RequestAsync();

        Assert.Equal(
            ["begin", "lock reg-ip", "lock reg-email", "lock mail-quota", "send", "save", "commit"],
            _unitOfWork.Events);

        PasswordResetEmailDto recorded = Assert.Single(_unitOfWork.SentEmails);
        Assert.Equal(HashOf(Email), recorded.EmailHash);
        Assert.Equal(IpAddress, recorded.IpAddress);

        using JsonDocument message = JsonDocument.Parse(Assert.Single(_resend.Bodies));
        string html = WebUtility.HtmlDecode(message.RootElement.GetProperty("html").GetString());
        Assert.Contains(
            "https://flashcard-trainer.online/#reset-password?email=user%40example.com&token=valid%2Btoken%2F%3D%3D\"",
            html,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task RequestPasswordReset_SendsWhenEveryCounterIsJustBelowItsLimit()
    {
        AddSent(Email, OtherIpAddress, minutesAgo: 16);
        AddSent("other@example.com", IpAddress, minutesAgo: 1, count: 4);
        AddSent("another@example.com", OtherIpAddress, minutesAgo: 1, count: 14);
        _unitOfWork.RegistrationEmails = 70;

        await RequestAsync();

        Assert.Single(_resend.Bodies);
    }

    [Theory]
    [InlineData("same address within 15 minutes")]
    [InlineData("two emails to the address per day")]
    [InlineData("five emails from the IP per day")]
    [InlineData("twenty reset emails per day")]
    [InlineData("ninety emails of any kind per day")]
    public async Task RequestPasswordReset_SendsNothingWhenLimitIsReached(string limit)
    {
        switch (limit)
        {
            case "same address within 15 minutes":
                AddSent(Email, OtherIpAddress, minutesAgo: 14);
                break;
            case "two emails to the address per day":
                AddSent(Email, OtherIpAddress, minutesAgo: 60, count: 2);
                break;
            case "five emails from the IP per day":
                AddSent("other@example.com", IpAddress, minutesAgo: 60, count: 5);
                break;
            case "twenty reset emails per day":
                AddSent("other@example.com", OtherIpAddress, minutesAgo: 60, count: 20);
                break;
            default:
                AddSent("other@example.com", OtherIpAddress, minutesAgo: 60, count: 19);
                _unitOfWork.RegistrationEmails = 71;
                break;
        }

        await AssertNothingSentAsync();
    }

    [Fact]
    public async Task RequestPasswordReset_IgnoresEmailsOlderThanOneDay()
    {
        AddSent(Email, IpAddress, minutesAgo: (24 * 60) + 1, count: 20);

        await RequestAsync();

        Assert.Single(_resend.Bodies);
    }

    [Fact]
    public async Task RequestPasswordReset_DeletesRecordsOlderThanThirtyDays()
    {
        AddSent(Email, OtherIpAddress, minutesAgo: 31 * 24 * 60, count: 2);
        AddSent(Email, OtherIpAddress, minutesAgo: 29 * 24 * 60);

        await RequestAsync();

        Assert.Equal([OtherIpAddress, IpAddress], _unitOfWork.SentEmails.Select(item => item.IpAddress));
    }

    [Theory]
    [InlineData("reg-ip")]
    [InlineData("reg-email")]
    [InlineData("mail-quota")]
    public async Task RequestPasswordReset_SendsNothingWithoutEveryLock(string unavailable)
    {
        _unitOfWork.UnavailableLockPrefix = unavailable;

        await AssertNothingSentAsync();
    }

    [Theory]
    [InlineData("unknown")]
    [InlineData("without password")]
    [InlineData("unconfirmed")]
    public async Task RequestPasswordReset_SendsNothingToAccountThatCannotReset(string account)
    {
        MakeUnableToReset(account);

        await AssertNothingSentAsync();
    }

    [Fact]
    public async Task RequestPasswordReset_HidesSendFailureAndDoesNotCountIt()
    {
        _resend.Status = HttpStatusCode.InternalServerError;

        await RequestAsync();

        Assert.Single(_resend.Bodies);
        Assert.Empty(_unitOfWork.SentEmails);
        Assert.Equal("rollback", _unitOfWork.Events[^1]);
    }

    [Theory]
    [InlineData("http://example.com")]
    [InlineData("https://example.com/path")]
    [InlineData("https://example.com/?query=1")]
    [InlineData("not-a-url")]
    public async Task RequestPasswordReset_RejectsUnsafeFrontendUrl(string frontendUrl)
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => RequestAsync(frontendUrl));

        Assert.Empty(_resend.Bodies);
        Assert.Equal("rollback", _unitOfWork.Events[^1]);
    }

    [Fact]
    public async Task ResetPassword_ChangesPasswordAndRevokesOlderTokens()
    {
        long issuedAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        Assert.True(await ResetAsync(FakeUserManager.ValidToken));

        Assert.Equal("new-password", _users.Password);
        Assert.Equal(["begin", "save", "commit"], _unitOfWork.Events);
        Assert.True(_unitOfWork.Revocations.Rows.ContainsKey("user-1"));
        Assert.True(_revocations.IsRevoked("user-1", issuedAt));
    }

    [Fact]
    public async Task ResetPassword_WithInvalidTokenRevokesNothing()
    {
        Assert.False(await ResetAsync("invalid"));

        Assert.Equal(["begin", "rollback"], _unitOfWork.Events);
        Assert.Empty(_unitOfWork.Revocations.Rows);
        Assert.False(_revocations.IsRevoked("user-1", 1));
    }

    [Fact]
    public async Task ResetPassword_DoesNotRevokeInMemoryWhenCommitFails()
    {
        _unitOfWork.FailCommit = true;

        await Assert.ThrowsAsync<InvalidOperationException>(() => ResetAsync(FakeUserManager.ValidToken));

        Assert.Equal("rollback", _unitOfWork.Events[^1]);
        Assert.False(_revocations.IsRevoked("user-1", 1));
    }

    [Theory]
    [InlineData("unknown")]
    [InlineData("without password")]
    [InlineData("unconfirmed")]
    public async Task ResetPassword_RejectsAccountThatCannotReset(string account)
    {
        MakeUnableToReset(account);

        Assert.False(await ResetAsync(FakeUserManager.ValidToken));
        Assert.Empty(_unitOfWork.Events);
    }

    private async Task AssertNothingSentAsync()
    {
        int recorded = _unitOfWork.SentEmails.Count;

        await RequestAsync();

        Assert.Empty(_resend.Bodies);
        Assert.Equal(recorded, _unitOfWork.SentEmails.Count);
        Assert.Equal("rollback", _unitOfWork.Events[^1]);
    }

    private void MakeUnableToReset(string account)
    {
        switch (account)
        {
            case "unknown":
                _users.User = null;
                break;
            case "without password":
                _users.Password = null;
                break;
            default:
                _users.User.EmailConfirmed = false;
                break;
        }
    }

    private void AddSent(string email, string ipAddress, int minutesAgo, int count = 1)
    {
        for (int i = 0; i < count; i++)
        {
            _unitOfWork.SentEmails.Add(new PasswordResetEmailDto
            {
                EmailHash = HashOf(email),
                IpAddress = ipAddress,
                SentAt = DateTime.UtcNow.AddMinutes(-minutesAgo)
            });
        }
    }

    private static string HashOf(string email)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(email.ToUpperInvariant())));
    }

    private Task RequestAsync(string frontendUrl = "https://flashcard-trainer.online")
    {
        return CreateService(frontendUrl).RequestPasswordResetAsync(
            $" {Email} ",
            IpAddress,
            TestContext.Current.CancellationToken);
    }

    private Task<bool> ResetAsync(string token)
    {
        return CreateService("https://flashcard-trainer.online").ResetPasswordAsync(new ResetPasswordDto
        {
            Email = $" {Email} ",
            Token = token,
            NewPassword = "new-password"
        });
    }

    private AuthService CreateService(string frontendUrl)
    {
        ResendClientOptions options = new() { ApiToken = "test", ThrowExceptions = true };

        return new AuthService(
            _unitOfWork,
            new JwtTokenGenerator(new JwtTokenOptions { TokenKey = new string('k', 64) }, _revocations),
            new GoogleAuthOptions(),
            new PasswordRecoveryOptions { FrontendBaseUrl = frontendUrl },
            new EmailOptions { FromEmail = "noreply@example.com", FromName = "Flashcard Trainer" },
            _users,
            _revocations,
            ResendClient.Create(options, _http),
            NullLogger<AuthService>.Instance);
    }
}
