using MongoDB.Bson;

namespace KramarDev.FlashcardTrainer.DAL.Learning.Database.Documents;

internal sealed class SetDocument
{
    public ObjectId Id { get; set; }
    public string UserName { get; set; }
    public string SetName { get; set; }
    public DateTime Created { get; set; }
    public DateTime Modified { get; set; }
    public DateTime? LastTrained { get; set; }
    public long UsedCharacters { get; set; }
    public int TotalCards { get; set; }
    public int LearntCards { get; set; }
}
