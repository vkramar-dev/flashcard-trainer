namespace KramarDev.FlashcardTrainer.IBIZ.Core;

public interface IStatisticsService
{
    Task<SetStatisticsDto[]> GetStatisticsAsync(string userName, CT cancellationToken);
}
