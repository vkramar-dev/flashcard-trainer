using KramarDev.FlashcardTrainer.DAL.Learning.Database;
using KramarDev.FlashcardTrainer.DAL.Learning.Database.Documents;
using KramarDev.FlashcardTrainer.IDAL.Learning;
using KramarDev.FlashcardTrainer.IDAL.Learning.Dto;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Linq;

namespace KramarDev.FlashcardTrainer.DAL.Learning;

internal sealed class CardsRepository : ICardsRepository
{
    private readonly LearningSession _session;
    private readonly IMongoCollection<CardDocument> _cards;

    internal CardsRepository(LearningSession session)
    {
        _session = session;
        _cards = session.Database.Cards;
    }

    public Task<CardProgressDto?> GetProgressAsync(string userName, string cardId, CT cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userName);
        if (!ObjectId.TryParse(cardId, out ObjectId id))
        {
            return Task.FromResult<CardProgressDto?>(null);
        }

        return _session.ExecuteAsync<CardProgressDto?>(async (session, token) =>
        {
            CardDocument card = await _cards.Find(session, item => item.Id == id && item.UserName == userName)
                .Project(item => new CardDocument
                {
                    SetId = item.SetId,
                    KnowCounter = item.KnowCounter,
                    NotKnowCounter = item.NotKnowCounter,
                    IsLearnt = item.IsLearnt
                })
                .FirstOrDefaultAsync(token);

            if (card == null)
            {
                return null;
            }

            return new CardProgressDto
            {
                SetId = card.SetId.ToString(),
                KnowCounter = card.KnowCounter,
                NotKnowCounter = card.NotKnowCounter,
                IsLearnt = card.IsLearnt
            };
        }, cancellationToken);
    }

    public Task UpdateProgressAsync(
        string userName, string cardId, CardProgressDto progress, bool isKnown, CT cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userName);
        ObjectId id = ObjectId.Parse(cardId);
        ObjectId setId = ObjectId.Parse(progress.SetId);

        return _session.ExecuteAsync(async (session, token) =>
        {
            UpdateDefinition<CardDocument> update = Builders<CardDocument>.Update
                .Set(card => card.KnowCounter, progress.KnowCounter)
                .Set(card => card.NotKnowCounter, progress.NotKnowCounter)
                .Set(card => card.IsLearnt, progress.IsLearnt);

            update = isKnown
                ? update.Inc(card => card.TotalKnow, 1)
                : update.Inc(card => card.TotalNotKnow, 1);

            UpdateResult saved = await _cards.UpdateOneAsync(session,
                card => card.Id == id && card.UserName == userName && card.SetId == setId,
                update, cancellationToken: token);

            if (saved.MatchedCount != 1)
            {
                throw new InvalidOperationException("The selected card was not updated.");
            }

            return saved;
        }, cancellationToken, TransactionMode.RequireActive);
    }

    public async Task<SetCardCountsDto[]> GetCountsBySetAsync(string userName, CT cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userName);

        List<SetCardCountsDto> counts = await _session.ExecuteAsync((session, token) =>
            _cards.Aggregate(session)
                .Match(card => card.UserName == userName)
                .Group(card => card.SetId, group => new SetCardCountsDto
                {
                    SetId = group.Key.ToString(),
                    TotalCards = group.Count(),
                    LearntCards = group.Sum(card => card.IsLearnt ? 1 : 0),
                    TotalShown = group.Sum(card => card.TotalKnow) + group.Sum(card => card.TotalNotKnow)
                })
                .ToListAsync(token), cancellationToken);

        return counts.ToArray();
    }

    public async Task<SetHardestCardsDto[]> GetHardestBySetAsync(
        string userName, int cardsPerSet, CT cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userName);

        // The id only keeps the order of equally hard cards the same on every call.
        List<SetHardestCardsDto> hardest = await _session.ExecuteAsync((session, token) =>
            _cards.Aggregate(session)
                .Match(card => card.UserName == userName && card.NotKnowCounter > card.KnowCounter)
                .SortByDescending(card => card.TotalNotKnow)
                .ThenBy(card => card.Id)
                .Group(card => card.SetId, group => new SetHardestCardsDto
                {
                    SetId = group.Key.ToString(),
                    Cards = group.FirstN(card => new HardCardDto
                    {
                        Id = card.Id.ToString(),
                        FrontSide = card.FrontSide,
                        BackSide = card.BackSide,
                        TotalKnow = card.TotalKnow,
                        TotalNotKnow = card.TotalNotKnow
                    }, cardsPerSet).ToArray()
                })
                .ToListAsync(token), cancellationToken);

        return hardest.ToArray();
    }

    public async Task<LearningCardDto[]> GetBySetAsync(string userName, string setId, CT cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userName);

        if (!ObjectId.TryParse(setId, out ObjectId id))
        {
            return Array.Empty<LearningCardDto>();
        }

        List<LearningCardDto> cards = await _session.ExecuteAsync((session, token) =>
            _cards.Find(session, card => card.UserName == userName && card.SetId == id)
                .SortBy(card => card.Id)
                .Project(card => new LearningCardDto
                {
                    Id = card.Id.ToString(),
                    FrontSide = card.FrontSide,
                    BackSide = card.BackSide,
                    KnowCounter = card.KnowCounter,
                    NotKnowCounter = card.NotKnowCounter,
                    IsLearnt = card.IsLearnt
                })
                .ToListAsync(token), cancellationToken);

        return cards.ToArray();
    }

    public Task<CardTextDto> GetTextAsync(string userName, string cardId, CT cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userName);

        if (!ObjectId.TryParse(cardId, out ObjectId id))
        {
            return Task.FromResult<CardTextDto>(null);
        }

        return _session.ExecuteAsync((session, token) =>
            _cards.Find(session, card => card.Id == id && card.UserName == userName)
                .Project(card => new CardTextDto
                {
                    Id = card.Id.ToString(),
                    SetId = card.SetId.ToString(),
                    FrontSide = card.FrontSide,
                    BackSide = card.BackSide
                })
                .FirstOrDefaultAsync(token), cancellationToken);
    }

    public Task AddAsync(string userName, string setId, CardTextDto[] cards, CT cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userName);
        ObjectId id = ObjectId.Parse(setId);

        CardDocument[] documents = Array.ConvertAll(cards, card => new CardDocument
        {
            SetId = id,
            UserName = userName,
            FrontSide = card.FrontSide,
            BackSide = card.BackSide
        });

        return _session.ExecuteAsync(async (session, token) =>
        {
            await _cards.InsertManyAsync(session, documents, cancellationToken: token);
            return documents.Length;
        }, cancellationToken, TransactionMode.RequireActive);
    }

    public Task UpdateTextsAsync(string userName, string setId, CardTextDto[] cards, CT cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userName);
        ObjectId parentId = ObjectId.Parse(setId);

        WriteModel<CardDocument>[] writes = new WriteModel<CardDocument>[cards.Length];
        for (int i = 0; i < cards.Length; i++)
        {
            CardTextDto card = cards[i];
            ObjectId id = ObjectId.Parse(card.Id);
            FilterDefinition<CardDocument> filter = Builders<CardDocument>.Filter.Where(
                item => item.Id == id && item.UserName == userName && item.SetId == parentId);

            writes[i] = new UpdateOneModel<CardDocument>(filter,
                Builders<CardDocument>.Update
                    .Set(item => item.FrontSide, card.FrontSide)
                    .Set(item => item.BackSide, card.BackSide));
        }

        return _session.ExecuteAsync(async (session, token) =>
        {
            BulkWriteResult<CardDocument> saved =
                await _cards.BulkWriteAsync(session, writes, cancellationToken: token);

            if (saved.MatchedCount != writes.Length)
            {
                throw new InvalidOperationException("The selected cards were not updated.");
            }

            return saved;
        }, cancellationToken, TransactionMode.RequireActive);
    }

    public Task DeleteExceptAsync(string userName, string setId, string[] keptCardIds, CT cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userName);
        ObjectId id = ObjectId.Parse(setId);

        FilterDefinitionBuilder<CardDocument> builder = Builders<CardDocument>.Filter;
        FilterDefinition<CardDocument> filter = builder.Eq(card => card.UserName, userName)
            & builder.Eq(card => card.SetId, id)
            & builder.Nin(card => card.Id, Array.ConvertAll(keptCardIds, ObjectId.Parse));

        return _session.ExecuteAsync((session, token) =>
            _cards.DeleteManyAsync(session, filter, cancellationToken: token),
            cancellationToken, TransactionMode.RequireActive);
    }
}
