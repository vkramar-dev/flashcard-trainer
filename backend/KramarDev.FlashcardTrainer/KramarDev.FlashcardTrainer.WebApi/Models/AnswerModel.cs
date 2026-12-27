namespace KramarDev.FlashcardTrainer.WebApi.Models;

public sealed class AnswerModel
{
    public string CardId { get; init; }

    public bool? IsKnown { get; init; }
}
