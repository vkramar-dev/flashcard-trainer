using System.Data;
using KramarDev.FlashcardTrainer.IDAL.Auth;
using KramarDev.FlashcardTrainer.IDAL.Auth.Dto;
using Microsoft.AspNetCore.Identity;

namespace KramarDev.FlashcardTrainer.UnitTests;

internal sealed class FakeAuthUnitOfWork :
    IAuthUnitOfWork,
    IUserRepository,
    IPasswordResetEmailRepository,
    ILockRepository
{
    private bool _inTransaction;

    // What happened, in order. Rollback is recorded only when a transaction was still open.
    public List<string> Events { get; } = [];

    public List<PasswordResetEmailDto> SentEmails { get; } = [];

    // Registration emails of other users, counted without separate attempts.
    public int RegistrationEmails { get; set; }

    public List<RegistrationAttemptDto> Attempts { get; } = [];

    public Dictionary<string, DateTime> BlockedIpAddresses { get; } = [];

    public string UnavailableLockPrefix { get; set; }

    public bool FailCommit { get; set; }

    public FakeUserTokenRevocationRepository Revocations { get; } = new();

    public IUserStore<IdentityUser> UserStore => throw new NotSupportedException();

    public IUserRepository Users => this;

    public IUserTokenRevocationRepository TokenRevocations => Revocations;

    public IPasswordResetEmailRepository PasswordResetEmails => this;

    public ILockRepository Locks => this;

    public Task InitializeAsync(CancellationToken cancellationToken)
    {
        throw new NotSupportedException();
    }

    public Task BeginTransactionAsync(CancellationToken cancellationToken)
    {
        _inTransaction = true;
        Events.Add("begin");
        return Task.CompletedTask;
    }

    public Task BeginTransactionAsync(IsolationLevel isolationLevel, CancellationToken cancellationToken)
    {
        return BeginTransactionAsync(cancellationToken);
    }

    public Task CommitAsync(CancellationToken cancellationToken)
    {
        if (FailCommit)
        {
            throw new InvalidOperationException("Commit failed.");
        }

        _inTransaction = false;
        Events.Add("commit");
        return Task.CompletedTask;
    }

    public Task RollbackAsync(CancellationToken cancellationToken)
    {
        if (_inTransaction)
        {
            _inTransaction = false;
            Events.Add("rollback");
        }

        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        Events.Add("save");
        return Task.CompletedTask;
    }

    public Task<bool> TryAcquireLockAsync(string resource, CancellationToken cancellationToken)
    {
        Assert.True(_inTransaction);
        Events.Add("lock " + resource.Split(':')[0]);
        return Task.FromResult(
            UnavailableLockPrefix == null ||
            !resource.StartsWith(UnavailableLockPrefix, StringComparison.Ordinal));
    }

    public Task<int> CountRegistrationEmailsSinceAsync(DateTime sinceUtc, CancellationToken cancellationToken)
    {
        return Task.FromResult(
            RegistrationEmails + Attempts.Count(item => item.CreatedAt >= sinceUtc));
    }

    public Task<int> CountRegistrationEmailsByIpAddressSinceAsync(
        string ipAddress,
        DateTime sinceUtc,
        CancellationToken cancellationToken)
    {
        return Task.FromResult(
            Attempts.Count(item => item.IpAddress == ipAddress && item.CreatedAt >= sinceUtc));
    }

    public Task<RegistrationAttemptDto> LockNewestRegistrationAttemptAsync(
        string normalizedEmail,
        CancellationToken cancellationToken)
    {
        Assert.True(_inTransaction);
        Events.Add("lock attempt");
        RegistrationAttemptDto row = Attempts.LastOrDefault(item => item.Email == normalizedEmail);
        return Task.FromResult(row == null ? null : Copy(row, row.Id));
    }

    public void AddRegistrationAttempt(RegistrationAttemptDto attempt)
    {
        Attempts.Add(Copy(attempt, Attempts.Count + 1));
    }

    public Task UpdateRegistrationAttemptAsync(
        RegistrationAttemptDto attempt,
        CancellationToken cancellationToken)
    {
        RegistrationAttemptDto row = Attempts.Single(item => item.Id == attempt.Id);
        row.FailCount = attempt.FailCount;
        row.IsCompleted = attempt.IsCompleted;
        return Task.CompletedTask;
    }

    public Task<bool> IsIpAddressBlockedAsync(
        string ipAddress,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        return Task.FromResult(
            BlockedIpAddresses.TryGetValue(ipAddress, out DateTime expiresAt) && expiresAt > nowUtc);
    }

    public void BlockIpAddress(string ipAddress, DateTime expiresAtUtc)
    {
        BlockedIpAddresses[ipAddress] = expiresAtUtc;
    }

    public Task DeleteRegistrationAttemptsBeforeAsync(DateTime cutoffUtc, CancellationToken cancellationToken)
    {
        Attempts.RemoveAll(item => item.CreatedAt < cutoffUtc);
        return Task.CompletedTask;
    }

    public Task DeleteExpiredIpAddressBlocksAsync(DateTime nowUtc, CancellationToken cancellationToken)
    {
        foreach (string ipAddress in BlockedIpAddresses.Keys.Where(key => BlockedIpAddresses[key] <= nowUtc).ToArray())
        {
            BlockedIpAddresses.Remove(ipAddress);
        }

        return Task.CompletedTask;
    }

    public Task<int> CountSinceAsync(DateTime sinceUtc, CancellationToken cancellationToken)
    {
        return Task.FromResult(SentEmails.Count(item => item.SentAt >= sinceUtc));
    }

    public Task<int> CountByEmailHashSinceAsync(
        string emailHash,
        DateTime sinceUtc,
        CancellationToken cancellationToken)
    {
        return Task.FromResult(
            SentEmails.Count(item => item.EmailHash == emailHash && item.SentAt >= sinceUtc));
    }

    public Task<int> CountByIpAddressSinceAsync(
        string ipAddress,
        DateTime sinceUtc,
        CancellationToken cancellationToken)
    {
        return Task.FromResult(
            SentEmails.Count(item => item.IpAddress == ipAddress && item.SentAt >= sinceUtc));
    }

    public void Add(PasswordResetEmailDto email)
    {
        SentEmails.Add(email);
    }

    public Task DeleteSentBeforeAsync(DateTime cutoffUtc, CancellationToken cancellationToken)
    {
        SentEmails.RemoveAll(item => item.SentAt < cutoffUtc);
        return Task.CompletedTask;
    }

    public void Dispose()
    {
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    // A copy, like the real repository: changes reach the row only through an update.
    private static RegistrationAttemptDto Copy(RegistrationAttemptDto attempt, int id)
    {
        return new RegistrationAttemptDto
        {
            Id = id,
            Email = attempt.Email,
            Code = attempt.Code,
            IpAddress = attempt.IpAddress,
            FailCount = attempt.FailCount,
            CreatedAt = attempt.CreatedAt,
            CodeExpAt = attempt.CodeExpAt,
            IsCompleted = attempt.IsCompleted
        };
    }
}
