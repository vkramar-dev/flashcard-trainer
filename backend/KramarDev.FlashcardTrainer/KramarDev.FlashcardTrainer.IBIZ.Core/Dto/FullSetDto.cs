using System.Text.Json.Serialization;

namespace KramarDev.FlashcardTrainer.IBIZ.Core.Dto;

public record FullSetDto
{
    public string Id { get; set; }

    public string Name { get; set; }

    public int TotalCards { get; set; }

    public int LearntCards { get; set; }

    public DateTime Created { get; set; }

    public DateTime Modified { get; set; }

    public DateTime? LastTrained { get; set; }

    // Only the account total is shown to the user.
    [JsonIgnore]
    public long UsedCharacters { get; set; }
}
