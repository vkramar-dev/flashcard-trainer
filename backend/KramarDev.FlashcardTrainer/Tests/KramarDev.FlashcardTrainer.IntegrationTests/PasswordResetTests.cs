using System.Buffers.Text;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KramarDev.FlashcardTrainer.BIZ.Core;
using KramarDev.FlashcardTrainer.IBIZ.Core;
using KramarDev.FlashcardTrainer.IDAL.Auth;
using KramarDev.FlashcardTrainer.WebApi;
using KramarDev.FlashcardTrainer.WebApi.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace KramarDev.FlashcardTrainer.IntegrationTests;

// A password reset must end all sessions that were started before it.
public sealed class PasswordResetTests : IDisposable
{
    private const string NewPassword = "Replacement123!";

    private readonly TestApp _app;

    // The tests pass the access tokens themselves to use an old one after a new one was issued.
    private readonly HttpClient _client;

    public PasswordResetTests(TestApp app)
    {
        _app = app;
        _client = app.CreateHttpsClient(handleCookies: false);
    }

    [Fact]
    public async Task Reset_RejectsTokenIssuedBefore()
    {
        string email = await _app.CreateUserAsync();
        string token = await LoginAsync(email, TestApp.Password);

        await ResetPasswordAsync(email);

        using HttpResponseMessage response = await GetMeAsync(token);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task Reset_RejectsOldPassword()
    {
        string email = await _app.CreateUserAsync();

        await ResetPasswordAsync(email);

        using HttpResponseMessage response = await PostLoginAsync(email, TestApp.Password);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Reset_AcceptsNewPassword()
    {
        string email = await _app.CreateUserAsync();

        await ResetPasswordAsync(email);

        using HttpResponseMessage response = await PostLoginAsync(email, NewPassword);
        AuthResponseModel user = await ApiUser.ReadAsync<AuthResponseModel>(response);
        Assert.Equal(email, user.Email);
    }

    [Fact]
    public async Task Reset_AcceptsTokenIssuedAfter()
    {
        string email = await _app.CreateUserAsync();
        await ResetPasswordAsync(email);

        // In the same second as the reset, so this also checks that the new token is not taken for an old one.
        string token = await LoginAsync(email, NewPassword);

        using HttpResponseMessage response = await GetMeAsync(token);
        AuthResponseModel user = await ApiUser.ReadAsync<AuthResponseModel>(response);
        Assert.Equal(email, user.Email);
    }

    [Fact]
    public async Task Reset_KeepsTokensOfOtherUsers()
    {
        string email = await _app.CreateUserAsync();
        string otherEmail = await _app.CreateUserAsync();
        string token = await LoginAsync(email, TestApp.Password);
        string otherToken = await LoginAsync(otherEmail, TestApp.Password);

        await ResetPasswordAsync(email);

        using HttpResponseMessage response = await GetMeAsync(token);
        using HttpResponseMessage otherResponse = await GetMeAsync(otherToken);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, otherResponse.StatusCode);
    }

    [Fact]
    public async Task ForgotPassword_SendsEmailAndKeepsToken()
    {
        string email = await _app.CreateUserAsync();
        string token = await LoginAsync(email, TestApp.Password);

        using HttpResponseMessage forgot = await _client.PostAsJsonAsync(
            "api/auth/forgot-password",
            new ForgotPasswordModel { Email = email },
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, forgot.StatusCode);
        Assert.Equal(1, _app.Emails.CountMessagesTo(email));

        using HttpResponseMessage response = await GetMeAsync(token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Reset_RejectsRenewedToken()
    {
        string email = await _app.CreateUserAsync();
        string token = await LoginAsync(email, TestApp.Password);
        long issuedAt = ReadIssuedAt(token);
        await WaitUntilAfterAsync(issuedAt);

        using HttpResponseMessage renewed = await GetMeAsync(token);
        string renewedToken = ReadToken(renewed);
        Assert.NotEqual(token, renewedToken);
        Assert.Equal(issuedAt, ReadIssuedAt(renewedToken));

        await ResetPasswordAsync(email);

        using HttpResponseMessage response = await GetMeAsync(token);
        using HttpResponseMessage renewedResponse = await GetMeAsync(renewedToken);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, renewedResponse.StatusCode);
    }

    [Fact]
    public async Task Token_WithoutValidUserIdOrIssueTime_IsRejected()
    {
        string email = await _app.CreateUserAsync();
        string userId = await _app.UseUserManagerAsync(
            async userManager => (await userManager.FindByEmailAsync(email)).Id);
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        using HttpResponseMessage valid = await GetMeAsync(CreateToken(email, userId, now));
        Assert.Equal(HttpStatusCode.OK, valid.StatusCode);

        (string Case, string Token)[] invalid =
        [
            ("no user id", CreateToken(email, null, now)),
            ("empty user id", CreateToken(email, "", now)),
            ("blank user id", CreateToken(email, " ", now)),
            ("boolean user id", CreateToken(email, true, now)),
            ("numeric user id", CreateToken(email, 12345, now)),
            ("no issue time", CreateToken(email, userId, null)),
            ("text issue time", CreateToken(email, userId, "not-a-timestamp"))
        ];

        foreach ((string name, string token) in invalid)
        {
            using HttpResponseMessage response = await GetMeAsync(token);
            Assert.True(response.StatusCode == HttpStatusCode.Unauthorized, $"{name}: {response.StatusCode}");
        }
    }

    [Fact]
    public async Task Reset_IsRememberedAfterRestart()
    {
        string email = await _app.CreateUserAsync();
        string oldToken = await LoginAsync(email, TestApp.Password);
        await ResetPasswordAsync(email);
        string newToken = await LoginAsync(email, NewPassword);

        // A restarted server reads the revocations from the database, like this new store.
        await using AsyncServiceScope scope = _app.Services.CreateAsyncScope();
        IAuthUnitOfWork unitOfWork = scope.ServiceProvider.GetRequiredService<IAuthUnitOfWork>();
        UserTokenRevocationStore store = new UserTokenRevocationStore();
        await store.InitializeAsync(unitOfWork.TokenRevocations, TestContext.Current.CancellationToken);

        string userId = ReadPayload(oldToken).GetProperty(AccessTokenDefaults.UserIdClaimType).GetString();
        Assert.True(store.IsRevoked(userId, ReadIssuedAt(oldToken)));
        Assert.False(store.IsRevoked(userId, ReadIssuedAt(newToken)));
    }

    [Fact]
    public async Task FailedReset_ChangesNothing()
    {
        string email = await _app.CreateUserAsync();
        string token = await LoginAsync(email, TestApp.Password);

        using HttpResponseMessage reset = await PostResetAsync(email, "not-a-valid-reset-token");
        Assert.Equal(HttpStatusCode.BadRequest, reset.StatusCode);

        using HttpResponseMessage response = await GetMeAsync(token);
        using HttpResponseMessage login = await PostLoginAsync(email, TestApp.Password);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    public void Dispose()
    {
        _client.Dispose();
    }

    private async Task ResetPasswordAsync(string email)
    {
        // The user gets this token by email.
        string resetToken = await _app.UseUserManagerAsync(async userManager =>
        {
            IdentityUser user = await userManager.FindByEmailAsync(email);
            return await userManager.GeneratePasswordResetTokenAsync(user);
        });

        using HttpResponseMessage response = await PostResetAsync(email, resetToken);
        response.EnsureSuccessStatusCode();
    }

    private Task<HttpResponseMessage> PostResetAsync(string email, string resetToken)
    {
        return _client.PostAsJsonAsync(
            "api/auth/reset-password",
            new ResetPasswordModel { Email = email, Token = resetToken, NewPassword = NewPassword });
    }

    private Task<HttpResponseMessage> PostLoginAsync(string email, string password)
    {
        return _client.PostAsJsonAsync("api/auth/login", new AuthModel { Email = email, Password = password });
    }

    private async Task<string> LoginAsync(string email, string password)
    {
        using HttpResponseMessage response = await PostLoginAsync(email, password);
        response.EnsureSuccessStatusCode();
        return ReadToken(response);
    }

    private async Task<HttpResponseMessage> GetMeAsync(string token)
    {
        using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, "api/auth/me");
        request.Headers.Add("Cookie", $"{AccessToken.CookieName}={token}");
        return await _client.SendAsync(request);
    }

    private static string ReadToken(HttpResponseMessage response)
    {
        string cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"));
        Assert.StartsWith($"{AccessToken.CookieName}=", cookie, StringComparison.Ordinal);
        return cookie.Split(';')[0].Split('=', 2)[1];
    }

    private static JsonElement ReadPayload(string token)
    {
        return JsonElement.Parse(Base64Url.DecodeFromChars(token.Split('.')[1]));
    }

    private static long ReadIssuedAt(string token)
    {
        return ReadPayload(token).GetProperty("iat").GetInt64();
    }

    // Issue times have whole seconds, so a renewed token could not be told from the first one before that.
    private static async Task WaitUntilAfterAsync(long unixSeconds)
    {
        while (DateTimeOffset.UtcNow.ToUnixTimeSeconds() <= unixSeconds)
        {
            await Task.Delay(50);
        }
    }

    // Signed with the real key, so only the content of the token can be the reason to reject it.
    private string CreateToken(string email, object userId, object issuedAt)
    {
        Dictionary<string, object> payload = new Dictionary<string, object>
        {
            [ClaimTypes.Name] = email,
            ["exp"] = DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds()
        };

        if (userId != null)
        {
            payload[AccessTokenDefaults.UserIdClaimType] = userId;
        }

        if (issuedAt != null)
        {
            payload["iat"] = issuedAt;
        }

        string content =
            Base64Url.EncodeToString("""{"alg":"HS512","typ":"JWT"}"""u8) + "." +
            Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(payload));
        byte[] key = Encoding.UTF8.GetBytes(_app.Services.GetRequiredService<JwtTokenOptions>().TokenKey);

        return content + "." + Base64Url.EncodeToString(HMACSHA512.HashData(key, Encoding.ASCII.GetBytes(content)));
    }
}
