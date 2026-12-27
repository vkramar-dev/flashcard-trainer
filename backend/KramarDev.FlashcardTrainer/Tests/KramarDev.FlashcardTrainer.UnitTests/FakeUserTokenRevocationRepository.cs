using KramarDev.FlashcardTrainer.IDAL.Auth;
using KramarDev.FlashcardTrainer.IDAL.Auth.Dto;

namespace KramarDev.FlashcardTrainer.UnitTests;

internal sealed class FakeUserTokenRevocationRepository : IUserTokenRevocationRepository
{
    public Dictionary<string, DateTime> Rows { get; } = [];

    public Task<UserTokenRevocationDto[]> GetAllAsync(CancellationToken cancellationToken)
    {
        UserTokenRevocationDto[] rows =
        [
            .. Rows.Select(row => new UserTokenRevocationDto
            {
                UserId = row.Key,
                RevokedAtUtc = row.Value
            })
        ];
        return Task.FromResult(rows);
    }

    public Task<DateTime?> GetRevokedAtUtcAsync(string userId, CancellationToken cancellationToken)
    {
        return Task.FromResult(
            Rows.TryGetValue(userId, out DateTime revokedAt) ? revokedAt : (DateTime?)null);
    }

    public Task SetRevokedAtUtcAsync(
        string userId,
        DateTime revokedAtUtc,
        CancellationToken cancellationToken)
    {
        Rows[userId] = revokedAtUtc;
        return Task.CompletedTask;
    }

    public Task DeleteRevokedBeforeAsync(DateTime cutoffUtc, CancellationToken cancellationToken)
    {
        foreach (string userId in Rows.Keys.Where(key => Rows[key] < cutoffUtc).ToArray())
        {
            Rows.Remove(userId);
        }

        return Task.CompletedTask;
    }
}
