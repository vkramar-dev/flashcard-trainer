namespace KramarDev.FlashcardTrainer.IBIZ.Core;

public interface IJwtTokenGenerator
{
    Task<string> GenerateTokenAsync(
        string userId,
        string userName,
        string email,
        string[] roles,
        DateTime? authenticatedAtUtc = null);
}
