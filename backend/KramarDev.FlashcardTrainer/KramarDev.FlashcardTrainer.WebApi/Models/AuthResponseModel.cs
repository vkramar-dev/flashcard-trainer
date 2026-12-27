namespace KramarDev.FlashcardTrainer.WebApi.Models;

// The access token is sent only in the cookie, so that scripts on the page cannot read it.
public sealed record AuthResponseModel
{
    public string Email { get; set; }
}
