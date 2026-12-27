using System.Collections.Concurrent;
using KramarDev.FlashcardTrainer.DAL.Learning.Database.Documents;
using MongoDB.Driver;

namespace KramarDev.FlashcardTrainer.DAL.Learning.Database;

internal sealed class LearningDb
{
    private const int NamespaceExists = 48;

    // When all connections are busy, operations wait in this queue.
    // The default is 500, and the driver fails every operation above it at once.
    private const int WaitQueueSize = 10_000;

    // MongoClient is thread-safe and owns the connection pool, so all units of work
    // share one instance per connection string until the process ends.
    private static readonly ConcurrentDictionary<string, LearningDb> _shared =
        new ConcurrentDictionary<string, LearningDb>();

    private readonly IMongoDatabase _database;

    private LearningDb(string connectionString)
    {
        MongoUrl url = new MongoUrl(connectionString);
        if (string.IsNullOrWhiteSpace(url.DatabaseName))
        {
            throw new ArgumentException("Specify the Learning database in the MongoDB URI.", nameof(connectionString));
        }

        MongoClientSettings settings = MongoClientSettings.FromUrl(url);
#pragma warning disable CS0618 // The driver has no replacement for this property. Remove this line when the driver removes it.
        settings.WaitQueueSize = WaitQueueSize;
#pragma warning restore CS0618

        _database = new MongoClient(settings).GetDatabase(url.DatabaseName);
        Settings = _database.GetCollection<SettingsDocument>("Settings");
        Sets = _database.GetCollection<SetDocument>("Sets");
        Cards = _database.GetCollection<CardDocument>("Cards");
        AccountLocks = _database.GetCollection<AccountLockDocument>("AccountLocks");
    }

    internal IMongoCollection<SettingsDocument> Settings { get; }
    internal IMongoCollection<SetDocument> Sets { get; }
    internal IMongoCollection<CardDocument> Cards { get; }
    internal IMongoCollection<AccountLockDocument> AccountLocks { get; }

    internal static LearningDb GetShared(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        return _shared.GetOrAdd(connectionString, value => new LearningDb(value));
    }

    internal async Task InitializeAsync(CancellationToken cancellationToken)
    {
        await EnsureCollectionAsync(Settings.CollectionNamespace.CollectionName, cancellationToken);
        await EnsureCollectionAsync(Sets.CollectionNamespace.CollectionName, cancellationToken);
        await EnsureCollectionAsync(Cards.CollectionNamespace.CollectionName, cancellationToken);
        await EnsureCollectionAsync(AccountLocks.CollectionNamespace.CollectionName, cancellationToken);

        // Every query is limited to one user, so the indexes start with the user name.
        // It can also be the shard key.
        CreateIndexModel<SetDocument> setIndex = new CreateIndexModel<SetDocument>(
            Builders<SetDocument>.IndexKeys
                .Ascending(set => set.UserName)
                .Ascending(set => set.SetName),
            new CreateIndexOptions { Name = "IX_Sets_UserName_SetName" });

        CreateIndexModel<CardDocument> cardIndex = new CreateIndexModel<CardDocument>(
            Builders<CardDocument>.IndexKeys
                .Ascending(card => card.UserName)
                .Ascending(card => card.SetId)
                .Ascending(card => card.IsLearnt),
            new CreateIndexOptions { Name = "IX_Cards_UserName_SetId_IsLearnt" });

        await Sets.Indexes.CreateOneAsync(setIndex, cancellationToken: cancellationToken);
        await Cards.Indexes.CreateOneAsync(cardIndex, cancellationToken: cancellationToken);
    }

    internal Task<IClientSessionHandle> StartSessionAsync(CT cancellationToken)
    {
        return _database.Client.StartSessionAsync(cancellationToken: cancellationToken);
    }

    private async Task EnsureCollectionAsync(string name, CancellationToken cancellationToken)
    {
        try
        {
            await _database.CreateCollectionAsync(name, cancellationToken: cancellationToken);
        }
        catch (MongoCommandException exception) when (exception.Code == NamespaceExists)
        {
            // Another instance may have created the collection during startup.
        }
    }
}
