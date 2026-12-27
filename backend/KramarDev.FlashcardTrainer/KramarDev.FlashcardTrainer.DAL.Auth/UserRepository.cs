using KramarDev.FlashcardTrainer.DAL.Auth.Database;
using KramarDev.FlashcardTrainer.DAL.Auth.Database.Tables;
using KramarDev.FlashcardTrainer.IDAL.Auth;
using KramarDev.FlashcardTrainer.IDAL.Auth.Dto;
using Microsoft.EntityFrameworkCore;

namespace KramarDev.FlashcardTrainer.DAL.Auth;

internal sealed class UserRepository : IUserRepository
{
    private readonly AuthDbContext _ctx;

    public UserRepository(AuthDbContext ctx)
    {
        _ctx = ctx;
    }

    public Task<int> CountRegistrationEmailsSinceAsync(DateTime sinceUtc, CT cancellationToken)
    {
        return _ctx.RegisteringUsers.CountAsync(
            item => item.CreatedAt >= sinceUtc,
            cancellationToken);
    }

    public Task<int> CountRegistrationEmailsByIpAddressSinceAsync(
        string ipAddress,
        DateTime sinceUtc,
        CT cancellationToken)
    {
        return _ctx.RegisteringUsers.CountAsync(
            item => item.IpAddress == ipAddress && item.CreatedAt >= sinceUtc,
            cancellationToken);
    }

    public async Task<RegistrationAttemptDto> LockNewestRegistrationAttemptAsync(
        string normalizedEmail,
        CT cancellationToken)
    {
        RegisteringUser row = await _ctx.RegisteringUsers
            .FromSql($"""
                SELECT TOP (1) *
                FROM [RegisteringUsers] WITH (UPDLOCK, ROWLOCK)
                WHERE [Email] = {normalizedEmail}
                ORDER BY [Id] DESC
                """)
            .AsTracking()
            .FirstOrDefaultAsync(cancellationToken);

        if (row == null)
        {
            return null;
        }

        return new RegistrationAttemptDto
        {
            Id = row.Id,
            Email = row.Email,
            Code = row.Code,
            IpAddress = row.IpAddress,
            FailCount = row.FailCount,
            CreatedAt = row.CreatedAt,
            CodeExpAt = row.CodeExpAt,
            IsCompleted = row.IsCompleted
        };
    }

    public void AddRegistrationAttempt(RegistrationAttemptDto attempt)
    {
        _ctx.RegisteringUsers.Add(new RegisteringUser
        {
            Email = attempt.Email,
            Code = attempt.Code,
            IpAddress = attempt.IpAddress,
            FailCount = attempt.FailCount,
            CreatedAt = attempt.CreatedAt,
            CodeExpAt = attempt.CodeExpAt,
            IsCompleted = attempt.IsCompleted
        });
    }

    public async Task UpdateRegistrationAttemptAsync(
        RegistrationAttemptDto attempt,
        CT cancellationToken)
    {
        // Returns the row already tracked by LockNewestRegistrationAttemptAsync without a new query.
        RegisteringUser row = await _ctx.RegisteringUsers.FindAsync([attempt.Id], cancellationToken)
            ?? throw new InvalidOperationException("The registration attempt was not found.");

        row.FailCount = attempt.FailCount;
        row.IsCompleted = attempt.IsCompleted;
    }

    public Task<bool> IsIpAddressBlockedAsync(
        string ipAddress,
        DateTime nowUtc,
        CT cancellationToken)
    {
        return _ctx.BlockedIpAddresses.AnyAsync(
            block => block.IpAddress == ipAddress && block.ExpAt > nowUtc,
            cancellationToken);
    }

    public void BlockIpAddress(string ipAddress, DateTime expiresAtUtc)
    {
        _ctx.BlockedIpAddresses.Add(new BlockedIpAddress
        {
            IpAddress = ipAddress,
            ExpAt = expiresAtUtc
        });
    }

    public Task DeleteRegistrationAttemptsBeforeAsync(DateTime cutoffUtc, CT cancellationToken)
    {
        return _ctx.RegisteringUsers
            .Where(item => item.CreatedAt < cutoffUtc)
            .ExecuteDeleteAsync(cancellationToken);
    }

    public Task DeleteExpiredIpAddressBlocksAsync(DateTime nowUtc, CT cancellationToken)
    {
        return _ctx.BlockedIpAddresses
            .Where(block => block.ExpAt <= nowUtc)
            .ExecuteDeleteAsync(cancellationToken);
    }
}
