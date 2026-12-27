using KramarDev.FlashcardTrainer.DAL.Auth.Database;
using KramarDev.FlashcardTrainer.DAL.Auth.Database.Tables;
using KramarDev.FlashcardTrainer.IDAL.Auth;
using KramarDev.FlashcardTrainer.IDAL.Auth.Dto;
using Microsoft.EntityFrameworkCore;

namespace KramarDev.FlashcardTrainer.DAL.Auth;

internal sealed class UserTokenRevocationRepository : IUserTokenRevocationRepository
{
    private readonly AuthDbContext _ctx;

    public UserTokenRevocationRepository(AuthDbContext ctx)
    {
        _ctx = ctx;
    }

    public Task<UserTokenRevocationDto[]> GetAllAsync(CT cancellationToken)
    {
        return _ctx.UserTokenRevocations
            .Select(item => new UserTokenRevocationDto
            {
                UserId = item.UserId,
                RevokedAtUtc = item.RevokedAtUtc
            })
            .ToArrayAsync(cancellationToken);
    }

    public Task<DateTime?> GetRevokedAtUtcAsync(string userId, CT cancellationToken)
    {
        return _ctx.UserTokenRevocations
            .Where(item => item.UserId == userId)
            .Select(item => (DateTime?)item.RevokedAtUtc)
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task SetRevokedAtUtcAsync(string userId, DateTime revokedAtUtc, CT cancellationToken)
    {
        UserTokenRevocation row = await _ctx.UserTokenRevocations
            .SingleOrDefaultAsync(item => item.UserId == userId, cancellationToken);

        if (row == null)
        {
            _ctx.UserTokenRevocations.Add(new UserTokenRevocation
            {
                UserId = userId,
                RevokedAtUtc = revokedAtUtc
            });
        }
        else
        {
            row.RevokedAtUtc = revokedAtUtc;
        }
    }

    public Task DeleteRevokedBeforeAsync(DateTime cutoffUtc, CT cancellationToken)
    {
        return _ctx.UserTokenRevocations
            .Where(item => item.RevokedAtUtc < cutoffUtc)
            .ExecuteDeleteAsync(cancellationToken);
    }
}
