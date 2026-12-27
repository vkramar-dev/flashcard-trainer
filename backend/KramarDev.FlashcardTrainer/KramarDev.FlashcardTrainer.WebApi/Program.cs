using KramarDev.FlashcardTrainer.BIZ.Core;
using KramarDev.FlashcardTrainer.DAL.Auth;
using KramarDev.FlashcardTrainer.DAL.Learning;
using KramarDev.FlashcardTrainer.IDAL.Auth;
using KramarDev.FlashcardTrainer.IDAL.Learning;
using KramarDev.FlashcardTrainer.WebApi;
using KramarDev.FlashcardTrainer.WebApi.Endpoints;
using KramarDev.FlashcardTrainer.WebApi.Extensions;
using KramarDev.FlashcardTrainer.IBIZ.Core;
using Microsoft.AspNetCore.Identity;
using Resend;

var builder = WebApplication.CreateBuilder(args);

string tokenKey = builder.Configuration["JWTSettings:FC_TokenKey"]
    ?? throw new InvalidOperationException("JWTSettings:FC_TokenKey was not found.");

string resendApiKey = builder.Configuration["Resend:FC_ApiKey"]
    ?? throw new InvalidOperationException("Resend:FC_ApiKey was not found.");

builder.Services.AddOpenApi();
builder.Services.AddJwtAuthentication(tokenKey);
builder.Services.AddAppRateLimiting(Constants.RateLimiterName);

builder.Services.AddScoped<IAuthUnitOfWork, AuthUnitOfWork>();
builder.Services.AddScoped<ILearningUnitOfWork, LearningUnitOfWork>();

// Identity uses the storage of the unit of work, so both share one transaction.
builder.Services.AddScoped<IUserStore<IdentityUser>>(
    services => services.GetRequiredService<IAuthUnitOfWork>().UserStore);

builder.Services.AddIdentityCore<IdentityUser>(options =>
{
    options.Password.RequireUppercase = false;
    options.Password.RequiredLength = 6;
    options.Password.RequireLowercase = false;
    options.User.RequireUniqueEmail = true;
    options.Password.RequireDigit = false;
    options.Password.RequireNonAlphanumeric = false;
})
    .AddDefaultTokenProviders();

// Applies to Identity data-protection tokens, including password resets.
builder.Services.Configure<DataProtectionTokenProviderOptions>(
    options => options.TokenLifespan = TimeSpan.FromHours(1));

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(builder =>
    {
        builder.WithOrigins(
                   "https://flashcard-trainer.online", "https://localhost:3000", "http://localhost:3000")
               .AllowAnyMethod()
               .AllowAnyHeader()
               .AllowCredentials();
    });
});

builder.Services.AddResend(options =>
{
    options.ApiToken = resendApiKey;
    options.ThrowExceptions = true;
})
    .ConfigureHttpClient(client =>
    {
        client.Timeout = TimeSpan.FromSeconds(10);
    });

builder.Services.AddSingleton(new JwtTokenOptions { TokenKey = tokenKey });
builder.Services.AddSingleton(new GoogleAuthOptions
{
    ClientId = builder.Configuration["GoogleAuth:FC_ClientId"]
});
builder.Services.AddSingleton(new PasswordRecoveryOptions
{
    FrontendBaseUrl = builder.Configuration["PasswordRecovery:FrontendBaseUrl"]
        ?? "https://flashcard-trainer.online"
});
builder.Services.AddSingleton(new EmailOptions
{
    FromEmail = builder.Configuration["Resend:FC_FromEmail"],
    FromName = builder.Configuration["Resend:FC_FromName"]
});

// One shared instance: BIZ writes revocations, the JWT check reads them.
builder.Services.AddSingleton<UserTokenRevocationStore>();
builder.Services.AddSingleton<IUserTokenRevocationStore>(
    services => services.GetRequiredService<UserTokenRevocationStore>());

builder.Services.AddLogClient(builder.Configuration, builder.Environment);

builder.Services.AddScoped<IAccountService, AccountService>();
builder.Services.AddScoped<IAppStateService, AppStateService>();
builder.Services.AddScoped<ISetsService, SetsService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IJwtTokenGenerator, JwtTokenGenerator>();
builder.Services.AddScoped<ISettingsService, SettingsService>();
builder.Services.AddScoped<IStatisticsService, StatisticsService>();
builder.Services.AddScoped<ITrainingService, TrainingService>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseAppExceptionHandler();
app.UseHttpsRedirection();

// Shared caches skip requests with an Authorization header by themselves, but not requests with a cookie.
app.Use((context, next) =>
{
    context.Response.Headers.CacheControl = "no-store";
    return next(context);
});

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

// The tests send more sign-in requests than the limit allows.
if (!app.Environment.IsEnvironment("Testing"))
{
    app.UseRateLimiter();
}

app.MapAuthEndpoints();
app.MapAppEndpoints();
app.MapSetsEndpoints();
app.MapSettingsEndpoints();
app.MapStatisticsEndpoints();
app.MapTrainingEndpoints();
app.MapLogEndpoints();

await using (AsyncServiceScope scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<ILearningUnitOfWork>()
        .InitializeAsync(app.Lifetime.ApplicationStopping);

    IAuthUnitOfWork unitOfWork = scope.ServiceProvider.GetRequiredService<IAuthUnitOfWork>();
    await unitOfWork.InitializeAsync(CancellationToken.None);

    if (app.Environment.IsEnvironment("Testing"))
    {
        await TestUserSeeder.SeedAsync(scope.ServiceProvider);
    }

    // Load revocations before accepting requests, so a restart cannot revive a revoked token.
    await app.Services.GetRequiredService<UserTokenRevocationStore>()
        .InitializeAsync(unitOfWork.TokenRevocations, CancellationToken.None);

    await scope.ServiceProvider.GetRequiredService<IAuthService>()
        .DeleteOldRequestsAsync(CancellationToken.None);
}

await app.Services.GetRequiredService<ILogClient>().LogAspNetInfoAsync(
    "Flashcard API started", Severity.Low, SourceType.Backend, addSystemData: true);

await app.RunAsync();
