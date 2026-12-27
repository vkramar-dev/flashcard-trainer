namespace KramarDev.FlashcardTrainer.IDAL.Auth.Dto;

public sealed class RegistrationAttemptDto
{
    // Assigned by the database.
    public int Id { get; init; }

    public string Email { get; init; }

    public string Code { get; init; }

    public string IpAddress { get; init; }

    public byte FailCount { get; set; }

    public DateTime CreatedAt { get; init; }

    public DateTime CodeExpAt { get; init; }

    public bool IsCompleted { get; set; }
}
