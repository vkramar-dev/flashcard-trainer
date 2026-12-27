using KramarDev.FlashcardTrainer.DAL.Learning.Database;
using KramarDev.FlashcardTrainer.IDAL.Learning;
using MongoDB.Driver;

namespace KramarDev.FlashcardTrainer.DAL.Learning;

internal sealed class AccountRepository : IAccountRepository
{
    private readonly LearningSession _session;

    internal AccountRepository(LearningSession session)
    {
        _session = session;
    }

    public Task DeleteAsync(string userName, CT cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userName);
        LearningDb database = _session.Database;

        return _session.ExecuteAsync(async (session, token) =>
        {
            // The lock document goes first: a parallel change of the account conflicts on it.
            await database.AccountLocks.DeleteOneAsync(
                session, item => item.UserName == userName, cancellationToken: token);
            await database.Cards.DeleteManyAsync(
                session, card => card.UserName == userName, cancellationToken: token);
            await database.Sets.DeleteManyAsync(
                session, set => set.UserName == userName, cancellationToken: token);
            return await database.Settings.DeleteOneAsync(
                session, item => item.UserName == userName, cancellationToken: token);
        }, cancellationToken, TransactionMode.JoinOrStart);
    }
}
