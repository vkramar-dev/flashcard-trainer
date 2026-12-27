using KramarDev.LogPlatform.LogClient;

namespace KramarDev.FlashcardTrainer.WebApi.Extensions;

public static class LogClientExtensions
{
    // Only production sends logs to the log server.
    public static IServiceCollection AddLogClient(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        if (!environment.IsProduction())
        {
            services.AddSingleton<ILogClient, EmptyLogger>();
            return services;
        }

        string secret = GetRequiredValue(configuration, "LogApi:Secret");
        string url = GetRequiredValue(configuration, "LogApi:Url");

        services.AddHttpContextAccessor();
        services.AddSingleton<ILogClient>(provider => new Logger(
            provider.GetRequiredService<IHttpContextAccessor>(),
            Product.FlashcardTrainer,
            secret,
            url));

        return services;
    }

    private static string GetRequiredValue(IConfiguration configuration, string key)
    {
        string value = configuration[key];

        // appsettings.json holds "***" placeholders; the real values come from the environment.
        if (string.IsNullOrWhiteSpace(value) || value.Contains("***", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"'{key}' is not configured. " +
                $"Set the {key.Replace(":", "__", StringComparison.Ordinal)} environment variable.");
        }

        return value;
    }
}
