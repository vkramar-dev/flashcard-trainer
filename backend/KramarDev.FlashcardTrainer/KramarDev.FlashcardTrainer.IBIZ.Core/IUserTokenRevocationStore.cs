namespace KramarDev.FlashcardTrainer.IBIZ.Core;

public interface IUserTokenRevocationStore
{
    bool IsRevoked(string userId, long issuedAtUnixSeconds);
}
