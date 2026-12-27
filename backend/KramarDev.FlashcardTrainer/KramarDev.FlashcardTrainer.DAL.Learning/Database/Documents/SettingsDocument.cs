using MongoDB.Bson.Serialization.Attributes;

namespace KramarDev.FlashcardTrainer.DAL.Learning.Database.Documents;

internal sealed class SettingsDocument
{
    [BsonId]
    public string UserName { get; set; }

    public LearningSettings Settings { get; set; }
}

internal sealed class LearningSettings
{
    public string ColorScheme { get; set; }
    public bool HideKnownCards { get; set; }
    public int MaxCardsPerTrainingSession { get; set; }
}
