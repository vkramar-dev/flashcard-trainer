using System.Linq.Expressions;
using KramarDev.FlashcardTrainer.DAL.Learning.Database;
using KramarDev.FlashcardTrainer.DAL.Learning.Database.Documents;
using KramarDev.FlashcardTrainer.IDAL.Learning;
using KramarDev.FlashcardTrainer.IDAL.Learning.Dto;
using MongoDB.Bson;
using MongoDB.Driver;

namespace KramarDev.FlashcardTrainer.DAL.Learning;

internal sealed class SetsRepository : ISetsRepository
{
    private static readonly Expression<Func<SetDocument, SetDto>> _projection = set => new SetDto
    {
        Id = set.Id.ToString(),
        SetName = set.SetName,
        Created = set.Created,
        Modified = set.Modified,
        LastTrained = set.LastTrained,
        TotalCards = set.TotalCards,
        LearntCards = set.LearntCards,
        UsedCharacters = set.UsedCharacters
    };

    private readonly LearningSession _session;
    private readonly IMongoCollection<SetDocument> _sets;

    internal SetsRepository(LearningSession session)
    {
        _session = session;
        _sets = session.Database.Sets;
    }

    public async Task<SetDto[]> GetAllAsync(string userName, CT cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userName);

        List<SetDto> sets = await _session.ExecuteAsync((session, token) =>
            _sets.Find(session, set => set.UserName == userName)
                .SortBy(set => set.SetName)
                .Project(_projection)
                .ToListAsync(token), cancellationToken);

        return sets.ToArray();
    }

    public Task<SetDto> GetByIdAsync(string userName, string setId, CT cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userName);

        if (!ObjectId.TryParse(setId, out ObjectId id))
        {
            return Task.FromResult<SetDto>(null);
        }

        return _session.ExecuteAsync((session, token) =>
            _sets.Find(session, set => set.UserName == userName && set.Id == id)
                .Project(_projection)
                .FirstOrDefaultAsync(token), cancellationToken);
    }

    public Task AdjustLearntCountAsync(string userName, string setId, int delta, CT cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userName);
        if (delta != 1 && delta != -1)
        {
            throw new ArgumentOutOfRangeException(nameof(delta));
        }

        ObjectId id = ObjectId.Parse(setId);
        return _session.ExecuteAsync(async (session, token) =>
        {
            FilterDefinitionBuilder<SetDocument> builder = Builders<SetDocument>.Filter;
            FilterDefinition<SetDocument> filter = builder.Where(set => set.Id == id && set.UserName == userName)
                & builder.Exists(set => set.TotalCards) & builder.Exists(set => set.LearntCards);

            filter &= delta > 0
                ? builder.Where(set => set.LearntCards >= 0 && set.LearntCards < set.TotalCards)
                : builder.Where(set => set.LearntCards > 0 && set.LearntCards <= set.TotalCards);

            UpdateResult saved = await _sets.UpdateOneAsync(session, filter,
                Builders<SetDocument>.Update.Inc(set => set.LearntCards, delta), cancellationToken: token);

            // The counts in the set are missing or wrong, so the cards are counted again.
            // The result already includes this answer: the card was updated in the same transaction.
            if (saved.MatchedCount == 0 && !await RecountAsync(session, userName, id, token))
            {
                throw new InvalidOperationException("The parent set was not found for this user.");
            }

            return true;
        }, cancellationToken, TransactionMode.RequireActive);
    }

    private async Task<bool> RecountAsync(
        IClientSessionHandle session, string userName, ObjectId id, CT cancellationToken)
    {
        SetCardCountsDto counts = await _session.Database.Cards.Aggregate(session)
            .Match(card => card.UserName == userName && card.SetId == id)
            .Group(card => card.SetId, group => new SetCardCountsDto
            {
                TotalCards = group.Count(),
                LearntCards = group.Sum(card => card.IsLearnt ? 1 : 0)
            })
            .FirstOrDefaultAsync(cancellationToken);

        UpdateDefinition<SetDocument> update = Builders<SetDocument>.Update
            .Set(set => set.TotalCards, counts?.TotalCards ?? 0)
            .Set(set => set.LearntCards, counts?.LearntCards ?? 0);

        UpdateResult saved = await _sets.UpdateOneAsync(session,
            set => set.UserName == userName && set.Id == id, update, cancellationToken: cancellationToken);

        return saved.MatchedCount == 1;
    }

    public Task SetLastTrainedAsync(
        string userName, string setId, DateTime trainedUtc, CT cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userName);
        ObjectId id = ObjectId.Parse(setId);

        return _session.ExecuteAsync((session, token) =>
            _sets.UpdateOneAsync(session,
                set => set.UserName == userName && set.Id == id,
                Builders<SetDocument>.Update.Set(set => set.LastTrained, trainedUtc),
                cancellationToken: token), cancellationToken);
    }

    public Task<string> CreateAsync(string userName, SetDto setDto, CT cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userName);
        ArgumentException.ThrowIfNullOrWhiteSpace(setDto.SetName);

        SetDocument document = new SetDocument
        {
            UserName = userName,
            SetName = setDto.SetName,
            Created = setDto.Created,
            Modified = setDto.Modified,
            LastTrained = setDto.LastTrained,
            UsedCharacters = setDto.UsedCharacters,
            TotalCards = setDto.TotalCards,
            LearntCards = setDto.LearntCards
        };

        return _session.ExecuteAsync(async (session, token) =>
        {
            await _sets.InsertOneAsync(session, document, cancellationToken: token);
            return document.Id.ToString();
        }, cancellationToken);
    }

    public Task UpdateAsync(string userName, SetDto setDto, CT cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userName);
        ArgumentException.ThrowIfNullOrWhiteSpace(setDto.SetName);

        return UpdateOneAsync(userName, setDto.Id,
            Builders<SetDocument>.Update
                .Set(item => item.SetName, setDto.SetName)
                .Set(item => item.Modified, setDto.Modified)
                .Set(item => item.UsedCharacters, setDto.UsedCharacters)
                .Set(item => item.TotalCards, setDto.TotalCards)
                .Set(item => item.LearntCards, setDto.LearntCards),
            cancellationToken);
    }

    public Task<long> GetUsedCharactersAsync(string userName, CT cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userName);

        // An account without sets has no group, and the default is zero.
        return _session.ExecuteAsync((session, token) =>
            _sets.Aggregate(session)
                .Match(set => set.UserName == userName)
                .Group(set => set.UserName, group => group.Sum(set => set.UsedCharacters))
                .FirstOrDefaultAsync(token), cancellationToken);
    }

    public Task RecordChangeAsync(
        string userName, string setId, long charactersDelta, DateTime modifiedUtc, CT cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userName);

        return UpdateOneAsync(userName, setId,
            Builders<SetDocument>.Update
                .Inc(set => set.UsedCharacters, charactersDelta)
                .Set(set => set.Modified, modifiedUtc),
            cancellationToken);
    }

    public Task<bool> DeleteAsync(string userName, string setId, CT cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userName);
        if (!ObjectId.TryParse(setId, out ObjectId id))
        {
            return Task.FromResult(false);
        }

        return _session.ExecuteAsync(async (session, token) =>
        {
            DeleteResult deleted = await _sets.DeleteOneAsync(session,
                set => set.UserName == userName && set.Id == id, cancellationToken: token);

            if (deleted.DeletedCount == 0)
            {
                return false;
            }

            // MongoDB has no cascade delete.
            await _session.Database.Cards.DeleteManyAsync(session,
                card => card.UserName == userName && card.SetId == id, cancellationToken: token);

            return true;
        }, cancellationToken, TransactionMode.JoinOrStart);
    }

    private Task<UpdateResult> UpdateOneAsync(
        string userName, string setId, UpdateDefinition<SetDocument> update, CT cancellationToken)
    {
        ObjectId id = ObjectId.Parse(setId);

        return _session.ExecuteAsync(async (session, token) =>
        {
            UpdateResult saved = await _sets.UpdateOneAsync(session,
                set => set.UserName == userName && set.Id == id, update, cancellationToken: token);

            if (saved.MatchedCount != 1)
            {
                throw new InvalidOperationException("The set was not found for this user.");
            }

            return saved;
        }, cancellationToken, TransactionMode.RequireActive);
    }
}
