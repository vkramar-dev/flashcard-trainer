using KramarDev.FlashcardTrainer.BIZ.Core;
using KramarDev.FlashcardTrainer.IBIZ.Core;

namespace KramarDev.FlashcardTrainer.UnitTests;

public class UserTokenRevocationStoreTests
{
    private const string UserId = "user-1";

    [Fact]
    public void IsRevoked_RejectsTokenIssuedBeforeOrAtRevocation()
    {
        UserTokenRevocationStore store = new();
        DateTime revokedAt = CurrentUtcSecond();
        store.RememberCommitted(UserId, revokedAt);

        Assert.True(store.IsRevoked(UserId, ToUnixSeconds(revokedAt) - 1));
        Assert.True(store.IsRevoked(UserId, ToUnixSeconds(revokedAt)));
        Assert.False(store.IsRevoked(UserId, ToUnixSeconds(revokedAt) + 1));
    }

    [Fact]
    public void IsRevoked_AllowsUserWithoutRevocationRecord()
    {
        UserTokenRevocationStore store = new();
        store.RememberCommitted(UserId, CurrentUtcSecond());

        Assert.False(store.IsRevoked("someone-else", 1));
    }

    [Fact]
    public void IssuedAtUtc_MovesToTheNextSecondWhenRevocationHappenedInTheSameSecond()
    {
        UserTokenRevocationStore store = new();
        DateTime revokedAt = CurrentUtcSecond();
        store.RememberCommitted(UserId, revokedAt);

        DateTime issuedAt = store.IssuedAtUtc(UserId, revokedAt.AddMilliseconds(400));

        Assert.Equal(revokedAt.AddSeconds(1), issuedAt);
        Assert.False(store.IsRevoked(UserId, ToUnixSeconds(issuedAt)));
    }

    [Fact]
    public void IsExpired_KeepsRecordThroughTokenLifetimeAndClockSkew()
    {
        DateTime revokedAt = new(2026, 12, 17, 12, 0, 0, DateTimeKind.Utc);
        DateTime stillNeeded = revokedAt + AccessTokenDefaults.Lifetime + AccessTokenDefaults.ClockSkew;

        Assert.False(UserTokenRevocationStore.IsExpired(revokedAt, stillNeeded));
        Assert.True(UserTokenRevocationStore.IsExpired(revokedAt, stillNeeded.AddSeconds(1)));
    }

    [Fact]
    public void RememberCommitted_DoesNotReplaceLaterRevocationWithEarlierOne()
    {
        UserTokenRevocationStore store = new();
        DateTime revokedAt = CurrentUtcSecond();
        store.RememberCommitted(UserId, revokedAt);

        store.RememberCommitted(UserId, revokedAt.AddSeconds(-10));

        Assert.True(store.IsRevoked(UserId, ToUnixSeconds(revokedAt)));
    }

    [Fact]
    public async Task InitializeAsync_LoadsActiveRevocationsAndDeletesExpiredOnes()
    {
        DateTime revokedAt = CurrentUtcSecond().AddHours(-1);
        FakeUserTokenRevocationRepository repository = new();
        // SQL Server returns datetime2 values without a DateTimeKind.
        repository.Rows[UserId] = DateTime.SpecifyKind(revokedAt, DateTimeKind.Unspecified);
        repository.Rows["expired"] = DateTime.UtcNow.AddDays(-2);
        UserTokenRevocationStore store = new();

        await store.InitializeAsync(repository, TestContext.Current.CancellationToken);

        Assert.True(store.IsRevoked(UserId, ToUnixSeconds(revokedAt)));
        Assert.False(store.IsRevoked(UserId, ToUnixSeconds(revokedAt) + 1));
        Assert.Equal([UserId], repository.Rows.Keys);
    }

    [Fact]
    public async Task PersistRevocationAsync_SavesCurrentSecond()
    {
        FakeUserTokenRevocationRepository repository = new();
        repository.Rows[UserId] = DateTime.UtcNow.AddHours(-1);
        DateTime before = CurrentUtcSecond();

        DateTime revokedAt = await UserTokenRevocationStore.PersistRevocationAsync(
            repository,
            UserId,
            TestContext.Current.CancellationToken);

        Assert.InRange(revokedAt, before, DateTime.UtcNow);
        Assert.Equal(0, revokedAt.Ticks % TimeSpan.TicksPerSecond);
        Assert.Equal(revokedAt, repository.Rows[UserId]);
    }

    [Fact]
    public async Task PersistRevocationAsync_KeepsLaterRevocation()
    {
        DateTime later = CurrentUtcSecond().AddMinutes(1);
        FakeUserTokenRevocationRepository repository = new();
        repository.Rows[UserId] = later;

        DateTime revokedAt = await UserTokenRevocationStore.PersistRevocationAsync(
            repository,
            UserId,
            TestContext.Current.CancellationToken);

        Assert.Equal(later, revokedAt);
        Assert.Equal(later, repository.Rows[UserId]);
    }

    private static DateTime CurrentUtcSecond()
    {
        DateTime now = DateTime.UtcNow;
        return now.AddTicks(-(now.Ticks % TimeSpan.TicksPerSecond));
    }

    private static long ToUnixSeconds(DateTime utc)
    {
        return new DateTimeOffset(utc).ToUnixTimeSeconds();
    }
}
