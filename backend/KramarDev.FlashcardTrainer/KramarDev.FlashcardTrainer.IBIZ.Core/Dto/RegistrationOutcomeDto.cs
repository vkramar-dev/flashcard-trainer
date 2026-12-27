namespace KramarDev.FlashcardTrainer.IBIZ.Core.Dto;

public sealed class RegistrationOutcomeDto<T>
{
    public T Value { get; init; }

    public RegistrationErrorDto Error { get; init; }

    public bool Succeeded => Error == null;

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Design",
        "CA1000:Do not declare static members on generic types",
        Justification = "Success and Failure are the factory methods of RegistrationOutcomeDto.")]
    public static RegistrationOutcomeDto<T> Success(T value)
    {
        return new RegistrationOutcomeDto<T> { Value = value };
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Design",
        "CA1000:Do not declare static members on generic types",
        Justification = "Success and Failure are the factory methods of RegistrationOutcomeDto.")]
    public static RegistrationOutcomeDto<T> Failure(RegistrationErrorDto error)
    {
        return new RegistrationOutcomeDto<T> { Error = error };
    }
}
