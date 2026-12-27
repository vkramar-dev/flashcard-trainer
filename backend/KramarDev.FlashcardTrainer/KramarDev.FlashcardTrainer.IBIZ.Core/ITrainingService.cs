namespace KramarDev.FlashcardTrainer.IBIZ.Core;

public interface ITrainingService
{
    Task<CardDto[]> StartAsync(string userName, string setId, bool shouldHide, CT cancellationToken);

    Task<bool> AnswerAsync(string userName, string cardId, bool isKnown, CT cancellationToken);
}
