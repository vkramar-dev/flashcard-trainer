using System.ComponentModel.DataAnnotations;

namespace KramarDev.FlashcardTrainer.WebApi.Models;

public sealed record SendRegistrationCodeModel
{
    [Required]
    [EmailAddress]
    [StringLength(ModelConstraints.UserNameMaxLength, MinimumLength = ModelConstraints.UserNameMinLength)]
    public string Email { get; init; }
}
