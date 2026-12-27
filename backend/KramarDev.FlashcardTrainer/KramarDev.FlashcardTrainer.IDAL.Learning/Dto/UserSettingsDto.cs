namespace KramarDev.FlashcardTrainer.IDAL.Learning.Dto;

public sealed class UserSettingsDto
{
    public string ColorScheme { get; init; }

    public bool HideKnownCards { get; init; }

    public int MaxCardsPerTrainingSession { get; init; }
}
