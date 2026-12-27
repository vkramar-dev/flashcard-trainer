namespace KramarDev.FlashcardTrainer.IDAL.Learning;

public interface ICardsRepository
{
    Task<CardProgressDto?> GetProgressAsync(string userName, string cardId, CT cancellationToken);

    // Requires an open transaction. The caller coordinates updates to the card and set.
    // Saves the new progress and adds the answer to the card's all-time totals.
    Task UpdateProgressAsync(
        string userName, string cardId, CardProgressDto progress, bool isKnown, CT cancellationToken);

    Task<SetCardCountsDto[]> GetCountsBySetAsync(string userName, CT cancellationToken);

    // Cards missed more often than known lately, most wrong answers of all time first.
    // Sets without such cards are not returned.
    Task<SetHardestCardsDto[]> GetHardestBySetAsync(string userName, int cardsPerSet, CT cancellationToken);

    // Returns the cards in the order they were added.
    Task<LearningCardDto[]> GetBySetAsync(string userName, string setId, CT cancellationToken);

    Task<CardTextDto> GetTextAsync(string userName, string cardId, CT cancellationToken);

    // These three require an open transaction. The caller also updates the counts in the set.
    // The caller also makes sure that all front sides in the set are different.
    Task AddAsync(string userName, string setId, CardTextDto[] cards, CT cancellationToken);

    Task UpdateTextsAsync(string userName, string setId, CardTextDto[] cards, CT cancellationToken);

    Task DeleteExceptAsync(string userName, string setId, string[] keptCardIds, CT cancellationToken);
}
