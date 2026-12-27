namespace KramarDev.FlashcardTrainer.IDAL.Learning;

public interface ISetsRepository
{
    Task<SetDto[]> GetAllAsync(string userName, CT cancellationToken);

    Task<SetDto> GetByIdAsync(string userName, string setId, CT cancellationToken);

    // Requires the same transaction as the card update. Delta must be +1 or -1.
    Task AdjustLearntCountAsync(string userName, string setId, int delta, CT cancellationToken);

    Task SetLastTrainedAsync(string userName, string setId, DateTime trainedUtc, CT cancellationToken);

    // Returns the id of the new set. The id in the argument is ignored.
    Task<string> CreateAsync(string userName, SetDto setDto, CT cancellationToken);

    // Requires the same transaction as the card changes.
    // Saves everything except the dates of creation and last training.
    Task UpdateAsync(string userName, SetDto setDto, CT cancellationToken);

    // Characters in all sets of the account.
    Task<long> GetUsedCharactersAsync(string userName, CT cancellationToken);

    // Requires the same transaction as the card update. Delta is the change in the number of characters.
    Task RecordChangeAsync(
        string userName, string setId, long charactersDelta, DateTime modifiedUtc, CT cancellationToken);

    // Deletes the set together with its cards. Returns false when there is no such set.
    Task<bool> DeleteAsync(string userName, string setId, CT cancellationToken);
}
