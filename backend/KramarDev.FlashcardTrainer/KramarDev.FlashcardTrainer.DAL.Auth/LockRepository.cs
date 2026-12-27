using System.Globalization;
using KramarDev.FlashcardTrainer.DAL.Auth.Database;
using KramarDev.FlashcardTrainer.IDAL.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace KramarDev.FlashcardTrainer.DAL.Auth;

internal sealed class LockRepository : ILockRepository
{
    private const int LockTimeoutMilliseconds = 10000;

    private readonly AuthDbContext _ctx;

    public LockRepository(AuthDbContext ctx)
    {
        _ctx = ctx;
    }

    public async Task<bool> TryAcquireLockAsync(string resource, CT cancellationToken)
    {
        System.Data.Common.DbConnection connection = _ctx.Database.GetDbConnection();
        await using System.Data.Common.DbCommand command = connection.CreateCommand();
        command.Transaction = _ctx.Database.CurrentTransaction?.GetDbTransaction()
            ?? throw new InvalidOperationException("An active transaction is required.");
        command.CommandText = """
            DECLARE @result int;
            EXEC @result = sp_getapplock
                @Resource = @resource,
                @LockMode = 'Exclusive',
                @LockOwner = 'Transaction',
                @LockTimeout = @timeout;
            SELECT @result;
            """;

        System.Data.Common.DbParameter resourceParameter = command.CreateParameter();
        resourceParameter.ParameterName = "@resource";
        resourceParameter.Value = resource;
        command.Parameters.Add(resourceParameter);

        System.Data.Common.DbParameter timeoutParameter = command.CreateParameter();
        timeoutParameter.ParameterName = "@timeout";
        timeoutParameter.Value = LockTimeoutMilliseconds;
        command.Parameters.Add(timeoutParameter);

        // Zero and one mean that the lock is granted. Negative values are failures, for example a timeout.
        object scalar = await command.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt32(scalar, CultureInfo.InvariantCulture) >= 0;
    }
}
