using KramarDev.FlashcardTrainer.IBIZ.Core;
using KramarDev.FlashcardTrainer.WebApi.Extensions;
using KramarDev.FlashcardTrainer.WebApi.Models;

namespace KramarDev.FlashcardTrainer.WebApi.Endpoints;

public static class TrainingEndpoints
{
    public static void MapTrainingEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder group = endpoints
            .MapGroup("/api/training")
            .WithTags("Training")
            .RequireAuthorization();

        group.MapPost("/start", StartAsync);
        group.MapPost("/answer", AnswerAsync);
    }

    private static async Task<IResult> StartAsync(
        HttpContext context,
        StartModel start,
        ITrainingService trainingService,
        CancellationToken cancellationToken)
    {
        if (start == null)
        {
            return Results.BadRequest();
        }

        return Results.Ok(await trainingService.StartAsync(
            context.UserName, start.SetId, start.ShouldHide, cancellationToken));
    }

    private static async Task<IResult> AnswerAsync(
        HttpContext context,
        AnswerModel answer,
        ITrainingService trainingService)
    {
        string userName = context.UserName;
        if (string.IsNullOrWhiteSpace(userName))
        {
            return Results.Unauthorized();
        }

        if (answer == null || string.IsNullOrWhiteSpace(answer.CardId) || !answer.IsKnown.HasValue)
        {
            return Results.BadRequest();
        }

        // The page does not wait for the answer to be saved. It must not be lost if the user closes the page.
        bool saved = await trainingService.AnswerAsync(
            userName, answer.CardId, answer.IsKnown.Value, CancellationToken.None);

        return saved ? Results.NoContent() : Results.NotFound();
    }
}
