using KramarDev.FlashcardTrainer.DAL.Learning.Database;
using KramarDev.FlashcardTrainer.DAL.Learning.Database.Documents;
using KramarDev.FlashcardTrainer.IDAL.Learning;
using MongoDB.Driver;

namespace KramarDev.FlashcardTrainer.DAL.Learning;

internal sealed class LockRepository : ILockRepository
{
    private readonly LearningSession _session;
    private readonly IMongoCollection<AccountLockDocument> _accountLocks;

    internal LockRepository(LearningSession session)
    {
        _session = session;
        _accountLocks = session.Database.AccountLocks;
    }

    public Task LockAccountAsync(string userName, CT cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userName);

        return _session.ExecuteAsync((session, token) =>
            _accountLocks.UpdateOneAsync(session,
                item => item.UserName == userName,
                Builders<AccountLockDocument>.Update.Inc(item => item.Version, 1),
                new UpdateOptions { IsUpsert = true }, token),
            cancellationToken, TransactionMode.RequireActive);
    }
}
