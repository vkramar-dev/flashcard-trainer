using KramarDev.FlashcardTrainer.IBIZ.Core;
using KramarDev.FlashcardTrainer.WebApi.Extensions;

namespace KramarDev.FlashcardTrainer.WebApi.Endpoints;

public static class StatisticsEndpoints
{
    public static void MapStatisticsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder group = endpoints
            .MapGroup("/api/statistics")
            .WithTags("Statistics")
            .RequireAuthorization();

        group.MapGet("/statistics", GetStatisticsAsync);
    }

    private static async Task<IResult> GetStatisticsAsync(
        HttpContext context,
        IStatisticsService statisticsService,
        CancellationToken cancellationToken)
    {
        return Results.Ok(await statisticsService.GetStatisticsAsync(context.UserName, cancellationToken));
    }
}
