using System.Data;
using KramarDev.FlashcardTrainer.DAL.Auth.Database;
using KramarDev.FlashcardTrainer.IDAL.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace KramarDev.FlashcardTrainer.DAL.Auth;

// The only public type of this assembly: replacing the storage must not affect other projects.
public sealed class AuthUnitOfWork : IAuthUnitOfWork
{
    private const string ConnectionStringName = "FC_AuthDb";

    private readonly AuthDbContext _ctx;
    private IDbContextTransaction _transaction;

    public AuthUnitOfWork(IConfiguration configuration, ILoggerFactory loggerFactory)
    {
        _ctx = new AuthDbContext(new DbContextOptionsBuilder<AuthDbContext>()
            .UseSqlServer(GetConnectionString(configuration))
            .UseLoggerFactory(loggerFactory)
            .Options);
        UserStore = new UserStore<IdentityUser, IdentityRole, AuthDbContext>(_ctx);
        Users = new UserRepository(_ctx);
        TokenRevocations = new UserTokenRevocationRepository(_ctx);
        PasswordResetEmails = new PasswordResetEmailRepository(_ctx);
        Locks = new LockRepository(_ctx);
    }

    public IUserStore<IdentityUser> UserStore { get; }

    public IUserRepository Users { get; }

    public IUserTokenRevocationRepository TokenRevocations { get; }

    public IPasswordResetEmailRepository PasswordResetEmails { get; }

    public ILockRepository Locks { get; }

    public Task InitializeAsync(CT cancellationToken)
    {
        return _ctx.Database.MigrateAsync(cancellationToken);
    }

    public async Task BeginTransactionAsync(CT cancellationToken)
    {
        _transaction = await _ctx.Database.BeginTransactionAsync(cancellationToken);
    }

    public async Task BeginTransactionAsync(IsolationLevel isolationLevel, CT cancellationToken)
    {
        _transaction = await _ctx.Database.BeginTransactionAsync(isolationLevel, cancellationToken);
    }

    public async Task CommitAsync(CT cancellationToken)
    {
        if (_transaction != null)
        {
            await _transaction.CommitAsync(cancellationToken);
            await _transaction.DisposeAsync();
            _transaction = null;
        }
    }

    public async Task RollbackAsync(CT cancellationToken)
    {
        if (_transaction == null)
        {
            return;
        }

        await using IDbContextTransaction transaction = _transaction;
        _transaction = null;

        await transaction.RollbackAsync(cancellationToken);
    }

    public Task SaveChangesAsync(CT cancellationToken)
    {
        return _ctx.SaveChangesAsync(cancellationToken);
    }

    public void Dispose()
    {
        _transaction?.Dispose();
        _transaction = null;
        UserStore.Dispose();
        _ctx.Dispose();
    }

    public async ValueTask DisposeAsync()
    {
        if (_transaction != null)
        {
            await _transaction.DisposeAsync();
            _transaction = null;
        }

        UserStore.Dispose();
        await _ctx.DisposeAsync();
    }

    private static string GetConnectionString(IConfiguration configuration)
    {
        string value = configuration.GetConnectionString(ConnectionStringName);

        // appsettings.json holds "***" placeholders; the real values come from the environment.
        if (string.IsNullOrWhiteSpace(value) || value.Contains("***", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Connection string '{ConnectionStringName}' is not configured. " +
                $"Set the ConnectionStrings__{ConnectionStringName} environment variable.");
        }

        return value;
    }
}
