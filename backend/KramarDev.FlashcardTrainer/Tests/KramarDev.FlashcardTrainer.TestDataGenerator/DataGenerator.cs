using KramarDev.FlashcardTrainer.BIZ.Core;
using KramarDev.FlashcardTrainer.DAL.Auth.Database;
using KramarDev.FlashcardTrainer.DAL.Learning;
using KramarDev.FlashcardTrainer.IDAL.Auth;
using KramarDev.FlashcardTrainer.IDAL.Learning.Dto;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace KramarDev.FlashcardTrainer.TestDataGenerator;

// Creates signed-in users with sets and cards for the load tests. Writes to the databases without the API.
// Reads the connection strings and the token key from the same environment variables as the backend.
// Start the backend once before: it creates the tables.
public static class DataGenerator
{
    private const string UserNamePrefix = "lt-";
    private const string UserNameSuffix = "@loadtest.invalid";
    private const string Password = "Load-test-1";
    private const int MinTextLength = 100;
    private const int MaxTextLength = 200;
    private const string Alphabet = "abcdefghijklmnopqrstuvwxyz";

    private static readonly IConfiguration _configuration =
        new ConfigurationBuilder().AddEnvironmentVariables().Build();

    private static readonly ParallelOptions _parallelOptions = new ParallelOptions { MaxDegreeOfParallelism = 8 };

    public static async Task<GeneratedUser[]> GenerateUsersWithSetsAndCardsAsync(
        int userCount,
        int setsPerUser,
        int cardsPerSet)
    {
        IdentityUser[] users = await CreateUsersAsync(userCount);

        await Parallel.ForEachAsync(users, _parallelOptions, async (user, cancellationToken) =>
        {
            await using LearningUnitOfWork unitOfWork = new LearningUnitOfWork(_configuration);
            for (int i = 1; i <= setsPerUser; i++)
            {
                await CreateSetAsync(unitOfWork, user.UserName, $"Set {i}", cardsPerSet, cancellationToken);
            }
        });

        JwtTokenGenerator tokenGenerator = new JwtTokenGenerator(
            new JwtTokenOptions { TokenKey = GetRequiredSetting("JWTSettings:FC_TokenKey") },
            new UserTokenRevocationStore());

        return await Task.WhenAll(users.Select(async user => new GeneratedUser(
            user.UserName,
            await tokenGenerator.GenerateTokenAsync(user.Id, user.UserName, user.Email, [RoleNames.User]))));
    }

    // Also deletes what is left from interrupted runs.
    public static async Task<int> ClearAllTestUsersAndTheirDataAsync()
    {
        await using AuthDbContext authDb = CreateAuthDb();
        IQueryable<IdentityUser> testUsers = authDb.Users.Where(user =>
            user.UserName.StartsWith(UserNamePrefix) && user.UserName.EndsWith(UserNameSuffix));
        string[] userNames = await testUsers.Select(user => user.UserName).ToArrayAsync();

        await Parallel.ForEachAsync(userNames, _parallelOptions, async (userName, cancellationToken) =>
        {
            await using LearningUnitOfWork unitOfWork = new LearningUnitOfWork(_configuration);
            foreach (SetDto set in await unitOfWork.Sets.GetAllAsync(userName, cancellationToken))
            {
                await unitOfWork.Sets.DeleteAsync(userName, set.Id, cancellationToken);
            }
        });

        // The users go last: without them the next run could not find their sets.
        return await testUsers.ExecuteDeleteAsync();
    }

    private static async Task<IdentityUser[]> CreateUsersAsync(int count)
    {
        // Hashing is slow on purpose, so all users share one hash.
        string passwordHash = new PasswordHasher<IdentityUser>().HashPassword(new IdentityUser(), Password);

        IdentityUser[] users = Enumerable.Range(0, count)
            .Select(_ => $"{UserNamePrefix}{Guid.NewGuid():N}{UserNameSuffix}")
            .Select(userName => new IdentityUser
            {
                UserName = userName,
                NormalizedUserName = userName.ToUpperInvariant(),
                Email = userName,
                NormalizedEmail = userName.ToUpperInvariant(),
                EmailConfirmed = true,
                PasswordHash = passwordHash,
                LockoutEnabled = true
            })
            .ToArray();

        await using AuthDbContext authDb = CreateAuthDb();
        IdentityRole role = await authDb.Roles.SingleAsync(role => role.Name == RoleNames.User);
        authDb.Users.AddRange(users);
        authDb.UserRoles.AddRange(users.Select(user =>
            new IdentityUserRole<string> { UserId = user.Id, RoleId = role.Id }));
        await authDb.SaveChangesAsync();

        return users;
    }

    private static async Task CreateSetAsync(
        LearningUnitOfWork unitOfWork,
        string userName,
        string setName,
        int cardCount,
        CancellationToken cancellationToken)
    {
        CardTextDto[] cards = Enumerable.Range(1, cardCount)
            .Select(number => new CardTextDto { FrontSide = CreateText(number), BackSide = CreateText(number) })
            .ToArray();

        DateTime now = DateTime.UtcNow;
        SetDto set = new SetDto
        {
            SetName = setName,
            Created = now,
            Modified = now,
            TotalCards = cards.Length,
            UsedCharacters = cards.Sum(card => card.FrontSide.Length + card.BackSide.Length)
        };

        await unitOfWork.BeginTransactionAsync(cancellationToken);
        string setId = await unitOfWork.Sets.CreateAsync(userName, set, cancellationToken);
        await unitOfWork.Cards.AddAsync(userName, setId, cards, cancellationToken);
        await unitOfWork.CommitAsync(cancellationToken);
    }

    // The number makes the fronts in a set different.
    private static string CreateText(int number)
    {
        string start = $"{number} ";
        int length = Random.Shared.Next(MinTextLength, MaxTextLength + 1);
        return start + Random.Shared.GetString(Alphabet, length - start.Length);
    }

    private static AuthDbContext CreateAuthDb()
    {
        return new AuthDbContext(new DbContextOptionsBuilder<AuthDbContext>()
            .UseSqlServer(GetRequiredSetting("ConnectionStrings:FC_AuthDb"))
            .Options);
    }

    private static string GetRequiredSetting(string key)
    {
        return _configuration[key]
            ?? throw new InvalidOperationException(
                $"Set the {key.Replace(":", "__", StringComparison.Ordinal)} environment variable.");
    }
}
