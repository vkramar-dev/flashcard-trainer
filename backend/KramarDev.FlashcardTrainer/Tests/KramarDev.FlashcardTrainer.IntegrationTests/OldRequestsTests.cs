using KramarDev.FlashcardTrainer.IBIZ.Core;
using KramarDev.FlashcardTrainer.IDAL.Auth;
using KramarDev.FlashcardTrainer.IDAL.Auth.Dto;
using Microsoft.Extensions.DependencyInjection;

namespace KramarDev.FlashcardTrainer.IntegrationTests;

// The privacy policy promises that these records are not kept forever.
public sealed class OldRequestsTests
{
    private const string IpAddress = "203.0.113.77";
    private const string ExpiredBlockIpAddress = "203.0.113.78";

    private readonly TestApp _app;

    public OldRequestsTests(TestApp app)
    {
        _app = app;
    }

    [Fact]
    public async Task DeleteOldRequests_KeepsLastThirtyDaysAndActiveBlocks()
    {
        await using AsyncServiceScope scope = _app.Services.CreateAsyncScope();
        IAuthUnitOfWork unitOfWork = scope.ServiceProvider.GetRequiredService<IAuthUnitOfWork>();
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        DateTime now = DateTime.UtcNow;
        DateTime longAgo = now.AddYears(-1);

        foreach (int daysAgo in new[] { 29, 31 })
        {
            unitOfWork.Users.AddRegistrationAttempt(new RegistrationAttemptDto
            {
                Email = "OLD@EXAMPLE.COM",
                Code = "123",
                IpAddress = IpAddress,
                CreatedAt = now.AddDays(-daysAgo),
                CodeExpAt = now.AddDays(-daysAgo)
            });
            unitOfWork.PasswordResetEmails.Add(new PasswordResetEmailDto
            {
                EmailHash = "hash",
                IpAddress = IpAddress,
                SentAt = now.AddDays(-daysAgo)
            });
        }

        unitOfWork.Users.BlockIpAddress(IpAddress, now.AddHours(1));
        unitOfWork.Users.BlockIpAddress(ExpiredBlockIpAddress, now.AddHours(-1));
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await scope.ServiceProvider.GetRequiredService<IAuthService>().DeleteOldRequestsAsync(cancellationToken);

        Assert.Equal(1, await unitOfWork.Users.CountRegistrationEmailsByIpAddressSinceAsync(
            IpAddress, longAgo, cancellationToken));
        Assert.Equal(1, await unitOfWork.PasswordResetEmails.CountByIpAddressSinceAsync(
            IpAddress, longAgo, cancellationToken));
        Assert.True(await unitOfWork.Users.IsIpAddressBlockedAsync(IpAddress, now, cancellationToken));

        // Asks about an earlier time, because an expired block does not count now even if it is still stored.
        Assert.False(await unitOfWork.Users.IsIpAddressBlockedAsync(
            ExpiredBlockIpAddress, longAgo, cancellationToken));
    }
}
