namespace KramarDev.FlashcardTrainer.IBIZ.Core.Dto;

public readonly struct StorageUsageDto
{
    public long UsedCharacters { get; init; }

    public long CharacterLimit { get; init; }
}
