using System.Globalization;

namespace KramarDev.FlashcardTrainer.IBIZ.Core;

// The change would make the cards of the account longer than allowed.
public sealed class AccountLimitException : Exception
{
    public AccountLimitException(long limit, long used)
        : base(string.Create(
            CultureInfo.InvariantCulture,
            $"This account is limited to {limit:N0} characters. Saving these cards would use {used:N0}."))
    {
        Limit = limit;
        Used = used;
    }

    public long Limit { get; }

    public long Used { get; }
}
