using System.Data.Common;
using System.Net;
using KramarDev.FlashcardTrainer.IntegrationTests;
using KramarDev.FlashcardTrainer.WebApi.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Driver;
using Testcontainers.MongoDb;
using Testcontainers.MsSql;

[assembly: AssemblyFixture(typeof(TestApp))]

namespace KramarDev.FlashcardTrainer.IntegrationTests;

// The whole application with real databases in Docker containers, which are deleted after the run.
// One instance serves all tests. Every test creates its own users, so the tests do not see each other's data.
public sealed class TestApp : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string Password = "Original123!";

    private readonly MsSqlContainer _sqlServer =
        new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    // Transactions need a replica set, even with a single server.
    private readonly MongoDbContainer _mongoDb = new MongoDbBuilder("mongo:8").WithReplicaSet().Build();

    public FakeEmailServer Emails { get; } = new FakeEmailServer();

    public async ValueTask InitializeAsync()
    {
        await Task.WhenAll(_sqlServer.StartAsync(), _mongoDb.StartAsync());

        // The first client starts the application.
        CreateClient().Dispose();
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _sqlServer.DisposeAsync();
        await _mongoDb.DisposeAsync();
    }

    public async Task<string> CreateUserAsync()
    {
        string email = $"{Guid.NewGuid():N}@example.com";
        await UseUserManagerAsync(async userManager =>
        {
            IdentityUser user = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true };
            IdentityResult result = await userManager.CreateAsync(user, Password);
            Assert.True(result.Succeeded, result.ToString());
            return user;
        });

        return email;
    }

    public async Task<ApiUser> SignInNewUserAsync()
    {
        return await SignInAsync(await CreateUserAsync());
    }

    public async Task<ApiUser> SignInAsync(string email)
    {
        HttpClient client = CreateHttpsClient(handleCookies: true);

        ApiUser user = new ApiUser(email, client);
        using HttpResponseMessage response = await user.PostAsync(
            "api/auth/login", new AuthModel { Email = email, Password = Password });
        response.EnsureSuccessStatusCode();

        return user;
    }

    public HttpClient CreateHttpsClient(bool handleCookies)
    {
        return CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = handleCookies
        });
    }

    public async Task<TResult> UseUserManagerAsync<TResult>(Func<UserManager<IdentityUser>, Task<TResult>> action)
    {
        await using AsyncServiceScope scope = Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>());
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        DbConnectionStringBuilder authDb = new DbConnectionStringBuilder
        {
            ConnectionString = _sqlServer.GetConnectionString(),
            ["Database"] = "FlashcardAuthDb"
        };

        MongoUrlBuilder learningDb = new MongoUrlBuilder(_mongoDb.GetConnectionString())
        {
            DatabaseName = "FlashcardLearningDb",
            AuthenticationSource = "admin"
        };

        builder.UseEnvironment("Testing");

        // These settings win over the settings files and environment variables.
        builder.UseSetting("ConnectionStrings:FC_AuthDb", authDb.ConnectionString);
        builder.UseSetting("ConnectionStrings:FC_LearningDb", learningDb.ToMongoUrl().Url);

        // The test server warns about every request with a size limit, because it cannot apply it.
        builder.UseSetting("Logging:LogLevel:Microsoft.AspNetCore", "Error");

        builder.ConfigureTestServices(services =>
        {
            services.AddTransient<IStartupFilter, ClientAddressFilter>();
            services.ConfigureHttpClientDefaults(client =>
                client.ConfigurePrimaryHttpMessageHandler(() => Emails));
        });
    }

    // The test server has no network connection, so requests come without a client address.
    private sealed class ClientAddressFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
        {
            return app =>
            {
                app.Use((context, nextMiddleware) =>
                {
                    context.Connection.RemoteIpAddress = IPAddress.Loopback;
                    return nextMiddleware(context);
                });
                next(app);
            };
        }
    }
}
