namespace KramarDev.FlashcardTrainer.IBIZ.Core.Dto;

public sealed class SettingsDto
{
    public string ColorScheme { get; set; }

    public bool HideKnownCards { get; set; }

    public int MaxCardsPerTrainingSession { get; set; }
}
