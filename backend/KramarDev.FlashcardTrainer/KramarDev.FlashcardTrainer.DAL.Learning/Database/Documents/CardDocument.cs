using MongoDB.Bson;

namespace KramarDev.FlashcardTrainer.DAL.Learning.Database.Documents;

internal sealed class CardDocument
{
    public ObjectId Id { get; set; }
    public ObjectId SetId { get; set; }
    public string UserName { get; set; }
    public string FrontSide { get; set; }
    public string BackSide { get; set; }

    // Recent progress. Training scales both counters down, so they are not totals.
    public int KnowCounter { get; set; }
    public int NotKnowCounter { get; set; }

    // All answers ever given, for statistics. Never scaled.
    public int TotalKnow { get; set; }
    public int TotalNotKnow { get; set; }

    public bool IsLearnt { get; set; }
}
