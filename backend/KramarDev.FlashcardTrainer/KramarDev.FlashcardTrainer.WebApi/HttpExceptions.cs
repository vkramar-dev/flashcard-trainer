namespace KramarDev.FlashcardTrainer.WebApi;

// The message is sent to the client.
public abstract class HttpException : Exception
{
    protected HttpException(int statusCode, string title, string clientMessage, Exception innerException)
        : base(clientMessage, innerException)
    {
        StatusCode = statusCode;
        Title = title;
    }

    public int StatusCode { get; }

    public string Title { get; }

    // Added to the response body: the error code and the values for its translation on the frontend.
    public Dictionary<string, object> Details { get; init; }
}

public sealed class Http400BadRequestException : HttpException
{
    public Http400BadRequestException(string clientMessage, Exception innerException)
        : base(StatusCodes.Status400BadRequest, "Bad request.", clientMessage, innerException)
    {
    }
}

public sealed class Http404NotFoundException : HttpException
{
    public Http404NotFoundException(string clientMessage, Exception innerException)
        : base(StatusCodes.Status404NotFound, "Not found.", clientMessage, innerException)
    {
    }
}

public sealed class Http409ConflictException : HttpException
{
    public Http409ConflictException(string clientMessage, Exception innerException)
        : base(StatusCodes.Status409Conflict, "Conflict.", clientMessage, innerException)
    {
    }
}
