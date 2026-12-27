namespace KramarDev.FlashcardTrainer.IBIZ.Core.Dto;

public sealed class AppStateDto
{
    public FullSetDto[] Sets { get; set; }

    public string UserName { get; set; }

    public SettingsDto Settings { get; set; }

    public StorageUsageDto Storage { get; set; }
}
