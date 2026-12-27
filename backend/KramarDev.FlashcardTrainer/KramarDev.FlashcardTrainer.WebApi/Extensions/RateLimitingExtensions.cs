using System.Threading.RateLimiting;

namespace KramarDev.FlashcardTrainer.WebApi.Extensions;

public static class RateLimitingExtensions
{
    public static IServiceCollection AddAppRateLimiting(
        this IServiceCollection services,
        string rateLimitName)
    {
        services.AddRateLimiter(options =>
        {
            options.AddPolicy(rateLimitName, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey:
                        ClientIp.Normalize(context.Connection.RemoteIpAddress)
                        ?? context.Connection.Id,
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 10,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                        AutoReplenishment = true
                    }));

            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        });

        return services;
    }
}
