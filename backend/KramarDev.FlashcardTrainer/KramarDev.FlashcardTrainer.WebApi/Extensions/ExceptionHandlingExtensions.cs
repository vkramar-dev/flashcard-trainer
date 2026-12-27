using System.ComponentModel.DataAnnotations;
using KramarDev.FlashcardTrainer.IBIZ.Core;
using Microsoft.AspNetCore.Diagnostics;

namespace KramarDev.FlashcardTrainer.WebApi.Extensions;

public static class ExceptionHandlingExtensions
{
    public static WebApplication UseAppExceptionHandler(this WebApplication app)
    {
        app.UseExceptionHandler(new ExceptionHandlerOptions
        {
            ExceptionHandler = HandleAsync,

            // Invalid input and missing data are not errors in the application log.
            SuppressDiagnosticsCallback = context =>
                Wrap(context.Exception) is HttpException or BadHttpRequestException
        });

        return app;
    }

    private static Task HandleAsync(HttpContext context)
    {
        Exception exception = context.Features.Get<IExceptionHandlerFeature>()?.Error;

        // The client does not wait for the log server.
        _ = context.RequestServices.GetRequiredService<ILogClient>().LogAspNetExceptionAsync(
            exception, "Global Handler", Severity.Medium, SourceType.Backend);

        IResult result = Wrap(exception) switch
        {
            HttpException known => Results.Problem(
                statusCode: known.StatusCode,
                title: known.Title,
                detail: known.Message,
                extensions: known.Details),

            // ASP.NET Core could not read the request, for example a malformed JSON body.
            BadHttpRequestException unreadable => Results.Problem(statusCode: unreadable.StatusCode),

            _ => Results.Problem(
                statusCode: StatusCodes.Status500InternalServerError,
                title: "An unexpected error occurred.",
                detail: "Please try again later.")
        };

        return result.ExecuteAsync(context);
    }

    // BIZ throws ordinary exceptions and knows nothing about HTTP. This is the only place that maps them.
    private static Exception Wrap(Exception exception)
    {
        return exception switch
        {
            ValidationException => new Http400BadRequestException(exception.Message, exception),

            AccountLimitException tooLong => new Http400BadRequestException(exception.Message, exception)
            {
                Details = new Dictionary<string, object>
                {
                    ["code"] = LearningErrorCodes.AccountLimitReached,
                    ["limit"] = tooLong.Limit,
                    ["used"] = tooLong.Used
                }
            },

            NotFoundException missing => new Http404NotFoundException(exception.Message, exception)
            {
                Details = new Dictionary<string, object>
                {
                    ["code"] = missing.Code
                }
            },

            DuplicateFrontException duplicate => new Http409ConflictException(exception.Message, exception)
            {
                Details = new Dictionary<string, object>
                {
                    ["code"] = LearningErrorCodes.DuplicateFront,
                    ["front"] = duplicate.Front
                }
            },

            _ => exception
        };
    }
}
