namespace KramarDev.FlashcardTrainer.BIZ.Core;

public sealed class AppStateService : IAppStateService
{
    private readonly ISetsService _setsService;
    private readonly ISettingsService _settingsService;

    public AppStateService(ISetsService setsService, ISettingsService settingsService)
    {
        _setsService = setsService;
        _settingsService = settingsService;
    }

    public async Task<AppStateDto> GetStateAsync(string userName, CT cancellationToken)
    {
        // The user waits for this response, so both reads run at the same time.
        Task<FullSetDto[]> setsTask = _setsService.GetSetsAsync(userName, cancellationToken);
        Task<SettingsDto> settingsTask = _settingsService.GetSettingsAsync(userName, cancellationToken);

        // Waits for both even if one fails: the unit of work must not be disposed while a read is running.
        await Task.WhenAll(setsTask, settingsTask);

        FullSetDto[] sets = await setsTask;

        return new AppStateDto
        {
            Sets = sets,
            UserName = userName,
            Settings = await settingsTask,
            Storage = new StorageUsageDto
            {
                UsedCharacters = sets.Sum(set => set.UsedCharacters),
                CharacterLimit = SetsService.AccountCharacterLimit
            }
        };
    }
}
