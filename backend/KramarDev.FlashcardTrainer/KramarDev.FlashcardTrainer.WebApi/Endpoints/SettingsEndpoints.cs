using KramarDev.FlashcardTrainer.IBIZ.Core;
using KramarDev.FlashcardTrainer.WebApi.Extensions;

namespace KramarDev.FlashcardTrainer.WebApi.Endpoints;

public static class SettingsEndpoints
{
    public static void MapSettingsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder group = endpoints
            .MapGroup("/api/settings")
            .WithTags("Settings")
            .RequireAuthorization();

        group.MapPut("/scheme", SetColorSchemeAsync);
        group.MapPut("/max-cards-per-training-session", SetMaxCardsPerTrainingSessionAsync);
        group.MapPut("/hide-known-cards", SetHideKnownCardsAsync);
    }

    private static async Task<IResult> SetColorSchemeAsync(
        string scheme,
        HttpContext context,
        ISettingsService settingsService,
        CancellationToken cancellationToken)
    {
        await settingsService.SetColorSchemeAsync(context.UserName, scheme, cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> SetMaxCardsPerTrainingSessionAsync(
        int maxCardsPerTrainingSession,
        HttpContext context,
        ISettingsService settingsService,
        CancellationToken cancellationToken)
    {
        await settingsService.SetMaxCardsPerTrainingSessionAsync(
            context.UserName, maxCardsPerTrainingSession, cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> SetHideKnownCardsAsync(
        bool hideKnownCards,
        HttpContext context,
        ISettingsService settingsService,
        CancellationToken cancellationToken)
    {
        await settingsService.SetHideKnownCardsAsync(context.UserName, hideKnownCards, cancellationToken);
        return Results.NoContent();
    }
}
