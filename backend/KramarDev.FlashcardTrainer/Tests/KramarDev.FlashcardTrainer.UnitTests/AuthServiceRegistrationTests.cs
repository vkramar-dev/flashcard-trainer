using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using KramarDev.FlashcardTrainer.BIZ.Core;
using KramarDev.FlashcardTrainer.IBIZ.Core;
using KramarDev.FlashcardTrainer.IBIZ.Core.Dto;
using KramarDev.FlashcardTrainer.IDAL.Auth;
using KramarDev.FlashcardTrainer.IDAL.Auth.Dto;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using Resend;

namespace KramarDev.FlashcardTrainer.UnitTests;

public sealed partial class AuthServiceRegistrationTests : IDisposable
{
    private const string Email = "user@example.com";
    private const string NormalizedEmail = "USER@EXAMPLE.COM";
    private const string IpAddress = "203.0.113.1";
    private const string OtherIpAddress = "203.0.113.2";
    private const string Code = "123";

    private readonly FakeAuthUnitOfWork _unitOfWork = new();
    private readonly FakeResendHandler _resend = new();
    private readonly FakeUserManager _users = new();
    private readonly HttpClient _http;

    public AuthServiceRegistrationTests()
    {
        _http = new HttpClient(_resend);
        _resend.OnSend = () => _unitOfWork.Events.Add("send");
    }

    public void Dispose()
    {
        _users.Dispose();
        _http.Dispose();
        _resend.Dispose();
    }

    [Fact]
    public async Task SendCode_SendsCodeWhileHoldingLocksThenRecordsAttempt()
    {
        DateTime before = DateTime.UtcNow;

        RegistrationOutcomeDto<SendRegistrationCodeResponseDto> result = await SendCodeAsync();

        Assert.True(result.Succeeded);
        Assert.Equal(
            ["begin", "lock reg-ip", "lock reg-email", "lock mail-quota", "send", "save", "commit"],
            _unitOfWork.Events);

        RegistrationAttemptDto attempt = Assert.Single(_unitOfWork.Attempts);
        Assert.Equal(NormalizedEmail, attempt.Email);
        Assert.Equal(IpAddress, attempt.IpAddress);
        Assert.Equal(0, attempt.FailCount);
        Assert.False(attempt.IsCompleted);
        Assert.InRange(attempt.CreatedAt, before, DateTime.UtcNow);
        Assert.Equal(attempt.CreatedAt.AddMinutes(5), attempt.CodeExpAt);
        Assert.Equal(attempt.CodeExpAt, result.Value.CodeExpAt);
        Assert.Matches("^[0-9]{3}$", attempt.Code);

        using JsonDocument message = JsonDocument.Parse(Assert.Single(_resend.Bodies));
        string html = message.RootElement.GetProperty("html").GetString();
        Assert.Equal(attempt.Code, SentCode().Match(html).Groups[1].Value);
    }

    [Fact]
    public async Task SendCode_SendsWhenEveryCounterIsJustBelowItsLimit()
    {
        AddAttempts(IpAddress, minutesAgo: 59, count: 4);
        _unitOfWork.RegistrationEmails = 65;
        AddResetEmails(20);

        Assert.True((await SendCodeAsync()).Succeeded);
        Assert.Single(_resend.Bodies);
    }

    [Fact]
    public async Task SendCode_BlocksIpForOneHourOnSixthSendWithinOneHour()
    {
        AddAttempts(IpAddress, minutesAgo: 59, count: 5);
        DateTime before = DateTime.UtcNow;

        await AssertCodeNotSentAsync(RegistrationErrorCodes.IpBlocked);

        Assert.InRange(
            _unitOfWork.BlockedIpAddresses[IpAddress],
            before.AddHours(1),
            DateTime.UtcNow.AddHours(1));
        Assert.Equal(["begin", "lock reg-ip", "lock reg-email", "save", "commit"], _unitOfWork.Events);
    }

    [Theory]
    [InlineData(IpAddress, 61)]
    [InlineData(OtherIpAddress, 1)]
    public async Task SendCode_DoesNotCountOldSendsOrOtherIpAddresses(string ipAddress, int minutesAgo)
    {
        AddAttempts(ipAddress, minutesAgo, count: 5);

        Assert.True((await SendCodeAsync()).Succeeded);
        Assert.Empty(_unitOfWork.BlockedIpAddresses);
    }

    [Fact]
    public async Task SendCode_DeletesAttemptsOlderThanThirtyDaysAndExpiredBlocks()
    {
        AddAttempts(OtherIpAddress, minutesAgo: 31 * 24 * 60, count: 2);
        AddAttempts(OtherIpAddress, minutesAgo: 29 * 24 * 60, count: 1);
        _unitOfWork.BlockedIpAddresses[OtherIpAddress] = DateTime.UtcNow.AddMinutes(-1);

        Assert.True((await SendCodeAsync()).Succeeded);

        Assert.Equal([OtherIpAddress, IpAddress], _unitOfWork.Attempts.Select(attempt => attempt.IpAddress));
        Assert.Empty(_unitOfWork.BlockedIpAddresses);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(-1, true)]
    public async Task SendCode_HonoursIpBlockUntilItExpires(int expiresInMinutes, bool sent)
    {
        _unitOfWork.BlockedIpAddresses[IpAddress] = DateTime.UtcNow.AddMinutes(expiresInMinutes);

        if (sent)
        {
            Assert.True((await SendCodeAsync()).Succeeded);
        }
        else
        {
            await AssertCodeNotSentAsync(RegistrationErrorCodes.IpBlocked);
        }
    }

    [Theory]
    [InlineData(70, 0)]
    [InlineData(69, 21)]
    public async Task SendCode_SendsNothingWhenDailyQuotaIsReached(int registrations, int resets)
    {
        _unitOfWork.RegistrationEmails = registrations;
        AddResetEmails(resets);

        await AssertCodeNotSentAsync(RegistrationErrorCodes.EmailQuotaReached);
        Assert.Equal("rollback", _unitOfWork.Events[^1]);
    }

    [Theory]
    [InlineData("reg-ip")]
    [InlineData("reg-email")]
    [InlineData("mail-quota")]
    public async Task SendCode_SendsNothingWithoutEveryLock(string unavailable)
    {
        _unitOfWork.UnavailableLockPrefix = unavailable;

        await AssertCodeNotSentAsync(RegistrationErrorCodes.TryAgain);
        Assert.Equal("rollback", _unitOfWork.Events[^1]);
    }

    [Fact]
    public async Task SendCode_SendsNothingToRegisteredEmail()
    {
        _users.User = new IdentityUser { Email = Email };

        await AssertCodeNotSentAsync(RegistrationErrorCodes.EmailAlreadyRegistered);
    }

    [Fact]
    public async Task SendCode_ReportsSendFailureAndDoesNotRecordIt()
    {
        _resend.Status = HttpStatusCode.InternalServerError;

        RegistrationOutcomeDto<SendRegistrationCodeResponseDto> result = await SendCodeAsync();

        Assert.Equal(RegistrationErrorCodes.EmailSendFailed, result.Error.Code);
        Assert.Empty(_unitOfWork.Attempts);
        Assert.Equal("rollback", _unitOfWork.Events[^1]);
    }

    [Fact]
    public async Task Register_CreatesConfirmedUserWithRoleAndCompletesAttempt()
    {
        AddAttempt();

        RegistrationOutcomeDto<AuthResponseDto> result = await RegisterAsync($" {Code} ");

        Assert.True(result.Succeeded);
        Assert.Equal(Email, result.Value.Email);
        Assert.NotEmpty(result.Value.Token);
        Assert.Equal(Email, _users.User.UserName);
        Assert.Equal(Email, _users.User.Email);
        Assert.True(_users.User.EmailConfirmed);
        Assert.Equal("new-password", _users.Password);
        Assert.Equal([RoleNames.User], _users.Roles);
        Assert.True(Assert.Single(_unitOfWork.Attempts).IsCompleted);
        Assert.Equal(
            ["begin", "lock reg-email", "lock attempt", "save", "commit"],
            _unitOfWork.Events);
    }

    [Fact]
    public async Task Register_AllowsThreeWrongCodesAndThenRejectsEvenTheRightOne()
    {
        AddAttempt();

        RegistrationErrorDto first = (await RegisterAsync("000")).Error;
        RegistrationErrorDto second = (await RegisterAsync("000")).Error;
        RegistrationErrorDto third = (await RegisterAsync("000")).Error;
        RegistrationErrorDto afterLimit = (await RegisterAsync(Code)).Error;

        Assert.Equal(RegistrationErrorCodes.InvalidCode, first.Code);
        Assert.Equal(2, first.AttemptsRemaining);
        Assert.Equal("Incorrect code. 2 attempts remaining.", first.Message);
        Assert.Equal(1, second.AttemptsRemaining);
        Assert.Equal("Incorrect code. 1 attempt remaining.", second.Message);
        Assert.Equal(RegistrationErrorCodes.TooManyAttempts, third.Code);
        Assert.Null(third.AttemptsRemaining);
        Assert.Equal(RegistrationErrorCodes.TooManyAttempts, afterLimit.Code);
        Assert.Equal(3, Assert.Single(_unitOfWork.Attempts).FailCount);
        Assert.Equal(3, _unitOfWork.Events.Count(item => item == "commit"));
        Assert.Null(_users.User);
    }

    [Fact]
    public async Task Register_AcceptsOnlyTheNewestCode()
    {
        AddAttempt("111");
        AddAttempt("222");

        Assert.Equal(RegistrationErrorCodes.InvalidCode, (await RegisterAsync("111")).Error.Code);
        Assert.True((await RegisterAsync("222")).Succeeded);
    }

    [Theory]
    [InlineData("no attempt", RegistrationErrorCodes.CodeRequired)]
    [InlineData("completed attempt", RegistrationErrorCodes.CodeRequired)]
    [InlineData("expired code", RegistrationErrorCodes.CodeExpired)]
    [InlineData("registered email", RegistrationErrorCodes.EmailAlreadyRegistered)]
    [InlineData("busy lock", RegistrationErrorCodes.TryAgain)]
    [InlineData("duplicate user", RegistrationErrorCodes.EmailAlreadyRegistered)]
    [InlineData("rejected password", RegistrationErrorCodes.InvalidRegistration)]
    [InlineData("role failure", RegistrationErrorCodes.InvalidRegistration)]
    public async Task Register_RollsBackWhenItCannotCreateTheAccount(string reason, string expectedCode)
    {
        switch (reason)
        {
            case "no attempt":
                break;
            case "completed attempt":
                AddAttempt(isCompleted: true);
                break;
            case "expired code":
                AddAttempt(minutesAgo: 5);
                break;
            case "registered email":
                AddAttempt();
                _users.User = new IdentityUser { Email = Email };
                break;
            case "busy lock":
                AddAttempt();
                _unitOfWork.UnavailableLockPrefix = "reg-email";
                break;
            case "duplicate user":
                AddAttempt();
                _users.CreateResult = IdentityResult.Failed(
                    new IdentityError { Code = "DuplicateUserName", Description = "Taken." });
                break;
            case "rejected password":
                AddAttempt();
                _users.CreateResult = IdentityResult.Failed(
                    new IdentityError { Code = "PasswordTooShort", Description = "Too short." });
                break;
            default:
                AddAttempt();
                _users.AddToRoleResult = IdentityResult.Failed();
                break;
        }

        RegistrationErrorDto error = (await RegisterAsync(Code)).Error;

        Assert.Equal(expectedCode, error.Code);
        Assert.False(string.IsNullOrWhiteSpace(error.Message));
        Assert.Equal("rollback", _unitOfWork.Events[^1]);
        Assert.DoesNotContain("commit", _unitOfWork.Events);
        Assert.All(_unitOfWork.Attempts, attempt => Assert.Equal(0, attempt.FailCount));
    }

    private async Task AssertCodeNotSentAsync(string expectedCode)
    {
        int recorded = _unitOfWork.Attempts.Count;

        RegistrationOutcomeDto<SendRegistrationCodeResponseDto> result = await SendCodeAsync();

        Assert.Equal(expectedCode, result.Error.Code);
        Assert.Empty(_resend.Bodies);
        Assert.Equal(recorded, _unitOfWork.Attempts.Count);
    }

    private void AddAttempts(string ipAddress, int minutesAgo, int count)
    {
        for (int i = 0; i < count; i++)
        {
            AddAttempt(email: "OTHER@EXAMPLE.COM", ipAddress: ipAddress, minutesAgo: minutesAgo);
        }
    }

    private void AddAttempt(
        string code = Code,
        string email = NormalizedEmail,
        string ipAddress = IpAddress,
        int minutesAgo = 0,
        bool isCompleted = false)
    {
        DateTime createdAt = DateTime.UtcNow.AddMinutes(-minutesAgo);
        _unitOfWork.AddRegistrationAttempt(new RegistrationAttemptDto
        {
            Email = email,
            Code = code,
            IpAddress = ipAddress,
            CreatedAt = createdAt,
            CodeExpAt = createdAt.AddMinutes(5),
            IsCompleted = isCompleted
        });
    }

    private void AddResetEmails(int count)
    {
        for (int i = 0; i < count; i++)
        {
            _unitOfWork.Add(new PasswordResetEmailDto
            {
                EmailHash = "hash",
                IpAddress = OtherIpAddress,
                SentAt = DateTime.UtcNow.AddHours(-1)
            });
        }
    }

    private Task<RegistrationOutcomeDto<SendRegistrationCodeResponseDto>> SendCodeAsync()
    {
        return CreateService().SendRegistrationCodeAsync(
            $" {Email} ",
            IpAddress,
            TestContext.Current.CancellationToken);
    }

    private Task<RegistrationOutcomeDto<AuthResponseDto>> RegisterAsync(string code)
    {
        return CreateService().RegisterAsync(
            new RegisterDto { Email = $" {Email} ", Password = "new-password", Code = code },
            TestContext.Current.CancellationToken);
    }

    private AuthService CreateService()
    {
        ResendClientOptions options = new() { ApiToken = "test", ThrowExceptions = true };
        UserTokenRevocationStore revocations = new();

        return new AuthService(
            _unitOfWork,
            new JwtTokenGenerator(new JwtTokenOptions { TokenKey = new string('k', 64) }, revocations),
            new GoogleAuthOptions(),
            new PasswordRecoveryOptions(),
            new EmailOptions { FromEmail = "noreply@example.com", FromName = "Flashcard Trainer" },
            _users,
            revocations,
            ResendClient.Create(options, _http),
            NullLogger<AuthService>.Instance);
    }

    [GeneratedRegex("<strong>([0-9]{3})</strong>")]
    private static partial Regex SentCode();
}
