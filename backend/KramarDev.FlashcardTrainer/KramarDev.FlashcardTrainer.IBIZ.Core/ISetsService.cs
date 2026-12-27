namespace KramarDev.FlashcardTrainer.IBIZ.Core;

public interface ISetsService
{
    Task<FullSetDto[]> GetSetsAsync(string userName, CT cancellationToken);

    Task<FullSetDto> CreateOrUpdateAsync(string userName, SetWithCardsDto setWithCards, CT cancellationToken);

    Task<SetWithCardsDto> GetSetWithCardsAsync(string userName, string setId, CT cancellationToken);

    // Returns how many sets were deleted: one, or zero when there is no such set.
    Task<int> DeleteSetAsync(string userName, string setId, CT cancellationToken);

    Task<ImportResultDto> ImportAsync(string userName,
        string setId, bool append, CardDto[] cards, CT cancellationToken);

    Task<ExportDataDto> ExportAsync(string userName, string setId, CT cancellationToken);

    Task<CardDto> UpdateCardSideAsync(string userName, string cardId, UpdateCardSideDto model, CT cancellationToken);

    Task<StorageUsageDto> GetStorageUsageAsync(string userName, CT cancellationToken);
}
