namespace KramarDev.FlashcardTrainer.WebApi.Endpoints;

public static class LogEndpoints
{
    public static void MapLogEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/log/write", Write)
            .WithTags("Log")
            .RequireAuthorization();
    }

    // Reserved for messages from the frontend. Nothing is written yet.
    private static IResult Write()
    {
        return Results.NoContent();
    }
}
