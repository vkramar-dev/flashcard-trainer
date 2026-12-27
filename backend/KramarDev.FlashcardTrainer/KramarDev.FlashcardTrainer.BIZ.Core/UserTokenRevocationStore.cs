using System.Collections.Concurrent;
using KramarDev.FlashcardTrainer.IDAL.Auth.Dto;

namespace KramarDev.FlashcardTrainer.BIZ.Core;

// Singleton: the in-memory copy lets every request be checked without a database query.
public sealed class UserTokenRevocationStore : IUserTokenRevocationStore
{
    private readonly ConcurrentDictionary<string, DateTime> _revokedAtUtc = new();

    public async Task InitializeAsync(
        IUserTokenRevocationRepository repository,
        CT cancellationToken)
    {
        await DeleteExpiredAsync(repository, cancellationToken);

        UserTokenRevocationDto[] rows = await repository.GetAllAsync(cancellationToken);

        _revokedAtUtc.Clear();
        foreach (UserTokenRevocationDto row in rows)
        {
            _revokedAtUtc[row.UserId] = AsUtc(row.RevokedAtUtc);
        }
    }

    // Call inside the caller's transaction, then RememberCommitted once it has committed.
    public static async Task<DateTime> PersistRevocationAsync(
        IUserTokenRevocationRepository repository,
        string userId,
        CT cancellationToken)
    {
        await DeleteExpiredAsync(repository, cancellationToken);

        DateTime revokedAt = TruncateToUtcSecond(DateTime.UtcNow);
        DateTime? current = await repository.GetRevokedAtUtcAsync(userId, cancellationToken);

        if (current.HasValue && AsUtc(current.Value) >= revokedAt)
        {
            return AsUtc(current.Value);
        }

        await repository.SetRevokedAtUtcAsync(userId, revokedAt, cancellationToken);
        return revokedAt;
    }

    public void RememberCommitted(string userId, DateTime revokedAtUtc)
    {
        DateTime revokedAt = AsUtc(revokedAtUtc);
        _revokedAtUtc.AddOrUpdate(
            userId,
            revokedAt,
            (_, current) => current >= revokedAt ? current : revokedAt);
        ForgetExpired(DateTime.UtcNow);
    }

    public bool IsRevoked(string userId, long issuedAtUnixSeconds)
    {
        if (string.IsNullOrEmpty(userId) ||
            !_revokedAtUtc.TryGetValue(userId, out DateTime revokedAt))
        {
            return false;
        }

        return issuedAtUnixSeconds <= ToUnixSeconds(revokedAt);
    }

    // A token issued in the same second as the revocation would be rejected,
    // so its issue time moves to the next second.
    public DateTime IssuedAtUtc(string userId, DateTime utcNow)
    {
        DateTime issuedAt = TruncateToUtcSecond(utcNow);
        if (!string.IsNullOrEmpty(userId) &&
            _revokedAtUtc.TryGetValue(userId, out DateTime revokedAt) &&
            issuedAt <= revokedAt)
        {
            return revokedAt.AddSeconds(1);
        }

        return issuedAt;
    }

    internal static bool IsExpired(DateTime revokedAtUtc, DateTime utcNow)
    {
        return AsUtc(revokedAtUtc) < ExpirationCutoff(utcNow);
    }

    private static Task DeleteExpiredAsync(
        IUserTokenRevocationRepository repository,
        CT cancellationToken)
    {
        return repository.DeleteRevokedBeforeAsync(
            ExpirationCutoff(DateTime.UtcNow),
            cancellationToken);
    }

    private void ForgetExpired(DateTime utcNow)
    {
        foreach (KeyValuePair<string, DateTime> entry in _revokedAtUtc)
        {
            if (IsExpired(entry.Value, utcNow))
            {
                _revokedAtUtc.TryRemove(entry);
            }
        }
    }

    private static DateTime ExpirationCutoff(DateTime utcNow)
    {
        return TruncateToUtcSecond(utcNow) - AccessTokenDefaults.Lifetime - AccessTokenDefaults.ClockSkew;
    }

    private static long ToUnixSeconds(DateTime utc)
    {
        return new DateTimeOffset(AsUtc(utc)).ToUnixTimeSeconds();
    }

    private static DateTime TruncateToUtcSecond(DateTime utc)
    {
        return new DateTime(utc.Ticks - (utc.Ticks % TimeSpan.TicksPerSecond), DateTimeKind.Utc);
    }

    private static DateTime AsUtc(DateTime value)
    {
        DateTime utc = value.Kind == DateTimeKind.Utc
            ? value
            : DateTime.SpecifyKind(value, DateTimeKind.Utc);
        return TruncateToUtcSecond(utc);
    }
}
