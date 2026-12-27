namespace KramarDev.FlashcardTrainer.WebApi;

public static class ModelConstraints
{
    public const int UserNameMaxLength = 255;

    public const int UserNameMinLength = 6;

    public const int PasswordMaxLength = 32;

    // Intentional minimum length. Matches the Identity password configuration.
    public const int PasswordMinLength = 6;
}
