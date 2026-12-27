using KramarDev.FlashcardTrainer.DAL.Auth.Database;
using KramarDev.FlashcardTrainer.DAL.Auth.Database.Tables;
using KramarDev.FlashcardTrainer.IDAL.Auth;
using KramarDev.FlashcardTrainer.IDAL.Auth.Dto;
using Microsoft.EntityFrameworkCore;

namespace KramarDev.FlashcardTrainer.DAL.Auth;

internal sealed class PasswordResetEmailRepository : IPasswordResetEmailRepository
{
    private readonly AuthDbContext _ctx;

    public PasswordResetEmailRepository(AuthDbContext ctx)
    {
        _ctx = ctx;
    }

    public Task<int> CountSinceAsync(DateTime sinceUtc, CT cancellationToken)
    {
        return _ctx.PasswordResetEmails.CountAsync(
            item => item.SentAt >= sinceUtc,
            cancellationToken);
    }

    public Task<int> CountByEmailHashSinceAsync(
        string emailHash,
        DateTime sinceUtc,
        CT cancellationToken)
    {
        return _ctx.PasswordResetEmails.CountAsync(
            item => item.EmailHash == emailHash && item.SentAt >= sinceUtc,
            cancellationToken);
    }

    public Task<int> CountByIpAddressSinceAsync(
        string ipAddress,
        DateTime sinceUtc,
        CT cancellationToken)
    {
        return _ctx.PasswordResetEmails.CountAsync(
            item => item.IpAddress == ipAddress && item.SentAt >= sinceUtc,
            cancellationToken);
    }

    public void Add(PasswordResetEmailDto email)
    {
        _ctx.PasswordResetEmails.Add(new PasswordResetEmail
        {
            EmailHash = email.EmailHash,
            IpAddress = email.IpAddress,
            SentAt = email.SentAt
        });
    }

    public Task DeleteSentBeforeAsync(DateTime cutoffUtc, CT cancellationToken)
    {
        return _ctx.PasswordResetEmails
            .Where(item => item.SentAt < cutoffUtc)
            .ExecuteDeleteAsync(cancellationToken);
    }
}
