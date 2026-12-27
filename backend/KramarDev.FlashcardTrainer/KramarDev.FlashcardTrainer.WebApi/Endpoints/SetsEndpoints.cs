using KramarDev.FlashcardTrainer.IBIZ.Core;
using KramarDev.FlashcardTrainer.IBIZ.Core.Dto;
using KramarDev.FlashcardTrainer.WebApi.Extensions;
using KramarDev.FlashcardTrainer.WebApi.Models;

namespace KramarDev.FlashcardTrainer.WebApi.Endpoints;

public static class SetsEndpoints
{
    public static void MapSetsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder group = endpoints
            .MapGroup("/api/sets")
            .WithTags("Sets")
            .RequireAuthorization();

        group.MapGet("/sets", GetSetsAsync);
        group.MapGet("/set-with-cards", GetSetWithCardsAsync);
        group.MapPost("/create-or-update", CreateOrUpdateAsync);
        group.MapPost("/{setId}/import", ImportAsync);
        group.MapGet("/{setId}/export", ExportAsync);
        group.MapPatch("/cards/{cardId}", UpdateCardSideAsync);
        group.MapDelete("/{setId}", DeleteAsync);
    }

    private static async Task<IResult> GetSetsAsync(
        HttpContext context,
        ISetsService setsService,
        CancellationToken cancellationToken)
    {
        return Results.Ok(await setsService.GetSetsAsync(context.UserName, cancellationToken));
    }

    private static async Task<IResult> GetSetWithCardsAsync(
        string setId,
        HttpContext context,
        ISetsService setsService,
        CancellationToken cancellationToken)
    {
        SetWithCardsDto set = await setsService.GetSetWithCardsAsync(
            context.UserName, setId, cancellationToken);

        return set == null ? Results.NotFound() : Results.Ok(set);
    }

    private static async Task<IResult> CreateOrUpdateAsync(
        SetWithCardsModel model,
        HttpContext context,
        ISetsService setsService,
        CancellationToken cancellationToken)
    {
        if (model == null)
        {
            return Results.BadRequest();
        }

        SetWithCardsDto set = new SetWithCardsDto
        {
            Id = model.Id,
            Name = model.Name,
            Cards = ToDto(model.Cards)
        };

        return Results.Ok(await setsService.CreateOrUpdateAsync(context.UserName, set, cancellationToken));
    }

    private static async Task<IResult> ImportAsync(
        string setId,
        ImportModel model,
        HttpContext context,
        ISetsService setsService,
        CancellationToken cancellationToken)
    {
        if (model == null)
        {
            return Results.BadRequest();
        }

        return Results.Ok(await setsService.ImportAsync(
            context.UserName, setId, model.Append, ToDto(model.Cards), cancellationToken));
    }

    private static async Task<IResult> ExportAsync(
        string setId,
        HttpContext context,
        ISetsService setsService,
        CancellationToken cancellationToken)
    {
        return Results.Ok(await setsService.ExportAsync(context.UserName, setId, cancellationToken));
    }

    private static async Task<IResult> UpdateCardSideAsync(
        string cardId,
        UpdateCardSideModel model,
        HttpContext context,
        ISetsService setsService,
        CancellationToken cancellationToken)
    {
        if (model == null)
        {
            return Results.BadRequest();
        }

        UpdateCardSideDto change = new UpdateCardSideDto
        {
            IsFrontSide = model.IsFrontSide,
            Text = model.Text
        };

        return Results.Ok(await setsService.UpdateCardSideAsync(
            context.UserName, cardId, change, cancellationToken));
    }

    // Returns how many sets were deleted: a set that does not exist is not an error.
    private static async Task<IResult> DeleteAsync(
        string setId,
        HttpContext context,
        ISetsService setsService,
        CancellationToken cancellationToken)
    {
        return Results.Ok(await setsService.DeleteSetAsync(context.UserName, setId, cancellationToken));
    }

    // Missing values are kept: the service checks them.
    private static CardDto[] ToDto(CardModel[] cards)
    {
        if (cards == null)
        {
            return null;
        }

        return Array.ConvertAll(cards, card => card == null ? null : new CardDto
        {
            Id = card.Id,
            Front = card.Front,
            Back = card.Back
        });
    }
}
