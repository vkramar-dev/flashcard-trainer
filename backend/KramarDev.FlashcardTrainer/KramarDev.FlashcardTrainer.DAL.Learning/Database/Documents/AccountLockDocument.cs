using MongoDB.Bson.Serialization.Attributes;

namespace KramarDev.FlashcardTrainer.DAL.Learning.Database.Documents;

// Holds no data. Transactions that change it at the same time conflict with each other.
internal sealed class AccountLockDocument
{
    [BsonId]
    public string UserName { get; set; }

    public long Version { get; set; }
}
