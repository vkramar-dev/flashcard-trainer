using KramarDev.FlashcardTrainer.IBIZ.Core;
using KramarDev.FlashcardTrainer.WebApi.Extensions;

namespace KramarDev.FlashcardTrainer.WebApi.Endpoints;

public static class AppEndpoints
{
    public static void MapAppEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder group = endpoints
            .MapGroup("/api/app")
            .WithTags("App");

        group.MapGet("/state", GetStateAsync)
            .RequireAuthorization();
        group.MapGet("/storage", GetStorageAsync)
            .RequireAuthorization();
        group.MapPost("/visit", RegisterVisit);
        group.MapGet("/ip", GetIp);
    }

    private static async Task<IResult> GetStateAsync(
        HttpContext context,
        IAppStateService appStateService,
        CancellationToken cancellationToken)
    {
        return Results.Ok(await appStateService.GetStateAsync(context.UserName, cancellationToken));
    }

    private static async Task<IResult> GetStorageAsync(
        HttpContext context,
        ISetsService setsService,
        CancellationToken cancellationToken)
    {
        return Results.Ok(await setsService.GetStorageUsageAsync(context.UserName, cancellationToken));
    }

    private static IResult RegisterVisit(ILogClient logger)
    {
        // The visitor does not wait for the log server.
        _ = logger.LogAspNetInfoAsync("Visit", Severity.Low, SourceType.Backend);

        return Results.NoContent();
    }

    // Shows which client address the server sees, for example behind a proxy.
    private static IResult GetIp(HttpContext context)
    {
        return Results.Text(context.IpAddress);
    }
}
