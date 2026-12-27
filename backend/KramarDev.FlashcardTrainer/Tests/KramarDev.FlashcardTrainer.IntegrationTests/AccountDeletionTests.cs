using System.Net;
using KramarDev.FlashcardTrainer.BIZ.Core;
using KramarDev.FlashcardTrainer.IBIZ.Core;
using KramarDev.FlashcardTrainer.IBIZ.Core.Dto;
using KramarDev.FlashcardTrainer.IDAL.Auth;
using KramarDev.FlashcardTrainer.IDAL.Learning;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace KramarDev.FlashcardTrainer.IntegrationTests;

public sealed class AccountDeletionTests
{
    private readonly TestApp _app;

    public AccountDeletionTests(TestApp app)
    {
        _app = app;
    }

    [Fact]
    public async Task Delete_RemovesEverythingOfTheAccountAndNothingOfOthers()
    {
        using ApiUser user = await _app.SignInNewUserAsync();
        await user.CreateSetAsync("Animals", ApiUser.Card("owl", "сова"), ApiUser.Card("cat", "кот"));
        using HttpResponseMessage scheme = await user.PutAsync("api/settings/scheme?scheme=coastal");
        scheme.EnsureSuccessStatusCode();

        using ApiUser other = await _app.SignInNewUserAsync();
        SetWithCardsDto otherSet = await other.CreateSetAsync("Birds", ApiUser.Card("owl", "сова"));

        using HttpResponseMessage response = await user.DeleteAccountAsync();

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Null(await FindAccountAsync(user.Email));
        Assert.Single((await other.GetSetAsync(otherSet.Id)).Cards);

        await using AsyncServiceScope scope = _app.Services.CreateAsyncScope();
        ILearningUnitOfWork learning = scope.ServiceProvider.GetRequiredService<ILearningUnitOfWork>();
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Assert.Empty(await learning.Sets.GetAllAsync(user.Email, cancellationToken));
        Assert.Empty(await learning.Cards.GetCountsBySetAsync(user.Email, cancellationToken));
        Assert.Null(await learning.Settings.GetAsync(user.Email, cancellationToken));
    }

    [Fact]
    public async Task Delete_EndsSessionsOnOtherDevicesAlsoAfterRestart()
    {
        using ApiUser user = await _app.SignInNewUserAsync();
        using ApiUser otherDevice = await _app.SignInAsync(user.Email);
        string userId = (await FindAccountAsync(user.Email)).Id;
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        using HttpResponseMessage response = await user.DeleteAccountAsync();
        response.EnsureSuccessStatusCode();

        using HttpResponseMessage state = await otherDevice.GetAsync("api/app/state");
        Assert.Equal(HttpStatusCode.Unauthorized, state.StatusCode);

        // A restarted server reads the revocations from the database, like this new store.
        await using AsyncServiceScope scope = _app.Services.CreateAsyncScope();
        IAuthUnitOfWork unitOfWork = scope.ServiceProvider.GetRequiredService<IAuthUnitOfWork>();
        UserTokenRevocationStore store = new UserTokenRevocationStore();
        await store.InitializeAsync(unitOfWork.TokenRevocations, TestContext.Current.CancellationToken);
        Assert.True(store.IsRevoked(userId, now));
    }

    [Fact]
    public async Task Delete_WhenSetsCannotBeDeleted_KeepsAccount()
    {
        using ApiUser user = await _app.SignInNewUserAsync();
        await user.CreateSetAsync("Animals", ApiUser.Card("owl", "сова"));

        await using AsyncServiceScope scope = _app.Services.CreateAsyncScope();
        IAccountService service = scope.ServiceProvider.GetRequiredService<IAccountService>();

        // Only the deletion of the sets can be canceled.
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.DeleteAsync(user.Email, new CancellationToken(canceled: true)));

        Assert.NotNull(await FindAccountAsync(user.Email));
        Assert.Single(await user.GetSetsAsync());
    }

    [Fact]
    public async Task Delete_WithoutSignIn_IsRejected()
    {
        using ApiUser stranger = new ApiUser(null, _app.CreateHttpsClient(handleCookies: true));

        using HttpResponseMessage response = await stranger.DeleteAccountAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private Task<IdentityUser> FindAccountAsync(string email)
    {
        return _app.UseUserManagerAsync(userManager => userManager.FindByEmailAsync(email));
    }
}
