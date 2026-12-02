using System.Data;
using System.Globalization;
using KramarDev.FlashcardTrainer.WebAPI;
using KramarDev.FlashcardTrainer.WebAPI.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace KramarDev.FlashcardTrainer.TestDataGenerator;

public static class DataGenerator
{
    const string TestUserLikePattern = "lt-%@loadtest.invalid";
    const string Password = "Load-test-1";
    const int MinTextLength = 100;
    const int MaxTextLength = 200;
    const string Alphabet = "abcdefghijklmnopqrstuvwxyz";
    const int CardBatchTarget = 100_000;
    const int DeleteBatchSize = 100_000;

    public static async Task<GeneratedUser[]> GenerateUsersWithSetsAndCardsAsync(
        int userCount,
        int setsPerUser,
        int cardsPerSet)
    {
        if (userCount < 0)
            throw new ArgumentOutOfRangeException(nameof(userCount));
        if (setsPerUser < 0)
            throw new ArgumentOutOfRangeException(nameof(setsPerUser));
        if (cardsPerSet < 0)
            throw new ArgumentOutOfRangeException(nameof(cardsPerSet));
        if (userCount == 0)
            return [];

        EnsureTextFitsDatabase();
        EnsureWithinAccountLimit(setsPerUser, cardsPerSet);

        (string connectionString, IConfiguration configuration) = ReadSettings();
        string runToken = Guid.NewGuid().ToString("N")[..16];
        string runPattern = "lt-" + runToken + "-%@loadtest.invalid";
        string passwordHash = new PasswordHasher<IdentityUser>().HashPassword(new IdentityUser(), Password);
        var results = new List<GeneratedUser>(userCount);

        using var store = new FixedRoleStore();
        using var services = new ServiceCollection().BuildServiceProvider();
        using var userManager = new UserManager<IdentityUser>(
            store,
            Options.Create(new IdentityOptions()),
            new PasswordHasher<IdentityUser>(),
            Array.Empty<IUserValidator<IdentityUser>>(),
            Array.Empty<IPasswordValidator<IdentityUser>>(),
            new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(),
            services,
            NullLogger<UserManager<IdentityUser>>.Instance);
        var tokenGenerator = new JwtTokenGenerator(userManager, configuration);

        await using var connection = new SqlConnection(PrepareConnectionString(connectionString));
        await connection.OpenAsync();
        await ExecuteAsync(connection, null, "SET XACT_ABORT ON;");
        string roleId = await GetUserRoleIdAsync(connection);

        int cardsPerUser = setsPerUser * cardsPerSet;
        int usersPerBatch = cardsPerUser == 0
            ? 2_000
            : Math.Clamp(CardBatchTarget / cardsPerUser, 1, 2_000);

        try
        {
            for (int offset = 0; offset < userCount; offset += usersPerBatch)
            {
                int count = Math.Min(usersPerBatch, userCount - offset);
                GeneratedUser[] batch = await InsertBatchAsync(
                    connection,
                    tokenGenerator,
                    passwordHash,
                    roleId,
                    runToken,
                    offset,
                    count,
                    setsPerUser,
                    cardsPerSet);
                results.AddRange(batch);
            }
        }
        catch (Exception creationError)
        {
            try
            {
                await DeleteMatchingUsersAsync(connectionString, runPattern);
            }
            catch (Exception cleanupError)
            {
                throw new InvalidOperationException(
                    "Generation failed and removing the partial test users also failed. " + cleanupError.Message,
                    creationError);
            }

            throw;
        }

        return results.ToArray();
    }

    public static async Task<int> ClearAllTestUsersAndTheirDataAsync()
    {
        (string connectionString, _) = ReadSettings();
        return await DeleteMatchingUsersAsync(connectionString, TestUserLikePattern);
    }

    static async Task<GeneratedUser[]> InsertBatchAsync(
        SqlConnection connection,
        JwtTokenGenerator tokenGenerator,
        string passwordHash,
        string roleId,
        string runToken,
        int offset,
        int count,
        int setsPerUser,
        int cardsPerSet)
    {
        var users = CreateTable(
            Text("Id", 450),
            Text("UserName", 256),
            Text("NormalizedUserName", 256),
            Text("Email", 256),
            Text("NormalizedEmail", 256),
            Bool("EmailConfirmed"),
            Text("PasswordHash", -1),
            Text("SecurityStamp", -1),
            Text("ConcurrencyStamp", -1),
            Bool("PhoneNumberConfirmed"),
            Bool("TwoFactorEnabled"),
            Bool("LockoutEnabled"),
            Int("AccessFailedCount"));

        var roles = CreateTable(Text("UserId", 450), Text("RoleId", 450));
        var names = CreateTable(Text("UserName", 255));
        var settings = CreateTable(
            Text("UserName", 255),
            Text("ColorScheme", 32),
            Bool("HideKnownCards"),
            Int("MaxCardsPerTrainingSession"));
        var sets = CreateTable(
            Text("UserName", 255),
            Text("Name", 100),
            Date("Created"),
            Date("Modified"),
            Long("UsedCharacters"));
        var cards = CreateTable(
            Int("LocalSetIndex"),
            Int("SetId"),
            Text("FrontSide", ModelConstraints.CardFrontMaxLength),
            Text("BackSide", ModelConstraints.CardBackMaxLength),
            Int("KnowCounter"),
            Int("NotKnowCounter"));

        var generated = new GeneratedUser[count];
        var setKeys = new string[checked(count * setsPerUser)];
        var random = new Random();
        var buffer = new char[MaxTextLength];
        var now = DateTime.UtcNow;

        users.BeginLoadData();
        roles.BeginLoadData();
        names.BeginLoadData();
        settings.BeginLoadData();
        sets.BeginLoadData();
        cards.BeginLoadData();

        int localSet = 0;
        for (int index = 0; index < count; index++)
        {
            string userName = UserNameFor(runToken, offset + index);
            string normalized = userName.ToUpperInvariant();
            string userId = Guid.NewGuid().ToString();
            string token = await tokenGenerator.GenerateTokenAsync(new IdentityUser
            {
                Id = userId,
                UserName = userName,
                Email = userName
            });

            generated[index] = new GeneratedUser(userName, token);
            users.Rows.Add(
                userId,
                userName,
                normalized,
                userName,
                normalized,
                true,
                passwordHash,
                Guid.NewGuid().ToString("N"),
                Guid.NewGuid().ToString(),
                false,
                false,
                true,
                0);
            roles.Rows.Add(userId, roleId);
            names.Rows.Add(userName);
            settings.Rows.Add(userName, "graphite", true, Constants.MaxCardsPerTrainingSessionDefault);

            for (int setIndex = 0; setIndex < setsPerUser; setIndex++)
            {
                string setName = "Set " + (setIndex + 1).ToString(CultureInfo.InvariantCulture);
                long usedCharacters = 0;
                for (int cardIndex = 0; cardIndex < cardsPerSet; cardIndex++)
                {
                    string front = RandomText(random, buffer, cardIndex);
                    string back = RandomText(random, buffer, cardIndex);
                    usedCharacters += front.Length + back.Length;
                    cards.Rows.Add(localSet, 0, front, back, 0, 0);
                }

                setKeys[localSet] = userName + "\u001f" + setName;
                sets.Rows.Add(userName, setName, now, now, usedCharacters);
                localSet++;
            }
        }

        users.EndLoadData();
        roles.EndLoadData();
        names.EndLoadData();
        settings.EndLoadData();
        sets.EndLoadData();
        cards.EndLoadData();

        await using SqlTransaction transaction = (SqlTransaction)await connection.BeginTransactionAsync();
        try
        {
            await ExecuteAsync(connection, transaction, "DROP TABLE IF EXISTS #BatchUsers; CREATE TABLE #BatchUsers (UserName nvarchar(255) NOT NULL PRIMARY KEY);");
            await BulkCopyAsync(connection, transaction, "#BatchUsers", names, 5_000);
            await BulkCopyAsync(connection, transaction, "dbo.AspNetUsers", users, 5_000);
            await BulkCopyAsync(connection, transaction, "dbo.AspNetUserRoles", roles, 5_000);
            await BulkCopyAsync(connection, transaction, "dbo.Settings", settings, 5_000);
            await BulkCopyAsync(connection, transaction, "dbo.Sets", sets, 5_000);

            if (cards.Rows.Count > 0)
            {
                Dictionary<string, int> setIds = await ReadSetIdsAsync(connection, transaction, sets.Rows.Count);
                for (int rowIndex = 0; rowIndex < cards.Rows.Count; rowIndex++)
                {
                    DataRow row = cards.Rows[rowIndex];
                    row["SetId"] = setIds[setKeys[(int)row["LocalSetIndex"]]];
                }

                await BulkCopyAsync(connection, transaction, "dbo.Cards", cards, 20_000);
            }

            await transaction.CommitAsync();
        }
        catch
        {
            try
            {
                await transaction.RollbackAsync();
            }
            catch (InvalidOperationException)
            {
            }

            throw;
        }

        return generated;
    }

    static async Task<Dictionary<string, int>> ReadSetIdsAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        int expected)
    {
        var ids = new Dictionary<string, int>(expected);
        await using var command = new SqlCommand("""
            SELECT s.Id, s.UserName, s.Name
            FROM dbo.Sets AS s
            INNER JOIN #BatchUsers AS u ON u.UserName = s.UserName
            """, connection, transaction);
        command.CommandTimeout = 0;

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            string key = reader.GetString(1) + "\u001f" + reader.GetString(2);
            ids.Add(key, reader.GetInt32(0));
        }

        if (ids.Count != expected)
            throw new InvalidOperationException("Inserted set ids could not be read back.");

        return ids;
    }

    static async Task<string> GetUserRoleIdAsync(SqlConnection connection)
    {
        await using var command = new SqlCommand(
            "SELECT Id FROM dbo.AspNetRoles WHERE NormalizedName = @name",
            connection);
        command.Parameters.Add("@name", SqlDbType.NVarChar, 256).Value = Constants.UserRole.ToUpperInvariant();
        object result = await command.ExecuteScalarAsync();
        if (result is not string roleId || roleId.Length == 0)
        {
            throw new InvalidOperationException(
                "The User role is missing. Apply the application migrations before generating test data.");
        }

        return roleId;
    }

    static async Task<int> DeleteMatchingUsersAsync(string connectionString, string pattern)
    {
        await using var connection = new SqlConnection(PrepareConnectionString(connectionString));
        await connection.OpenAsync();
        await ExecuteAsync(connection, null, "SET XACT_ABORT ON;");

        int users = await ScalarAsync(
            connection,
            "SELECT COUNT(*) FROM dbo.AspNetUsers WHERE UserName LIKE @pattern",
            pattern);
        if (users == 0)
            return 0;

        await ExecuteBatchesAsync(connection, """
            DELETE TOP (@batch) c
            FROM dbo.Cards AS c
            INNER JOIN dbo.Sets AS s ON s.Id = c.SetId
            WHERE s.UserName LIKE @pattern
            """, pattern);

        await ExecuteBatchesAsync(connection, """
            DELETE TOP (@batch)
            FROM dbo.Sets
            WHERE UserName LIKE @pattern
            """, pattern);

        await ExecuteAsync(connection, null, """
            DELETE FROM dbo.Settings WHERE UserName LIKE @pattern
            """, pattern);
        await ExecuteAsync(connection, null, """
            DELETE FROM dbo.RegisteringUsers WHERE Email LIKE @pattern
            """, pattern);
        await ExecuteBatchesAsync(connection, """
            DELETE TOP (@batch)
            FROM dbo.AspNetUsers
            WHERE UserName LIKE @pattern
            """, pattern);

        return users;
    }

    static async Task ExecuteBatchesAsync(SqlConnection connection, string sql, string pattern)
    {
        while (true)
        {
            int affected = await ExecuteAsync(connection, null, sql, pattern, DeleteBatchSize);
            if (affected == 0)
                break;
        }
    }

    static async Task<int> ExecuteAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        string sql,
        string pattern = null,
        int batch = 0)
    {
        await using var command = new SqlCommand(sql, connection, transaction);
        command.CommandTimeout = 0;
        if (pattern != null)
            command.Parameters.Add("@pattern", SqlDbType.NVarChar, 256).Value = pattern;
        if (batch > 0)
            command.Parameters.Add("@batch", SqlDbType.Int).Value = batch;
        return await command.ExecuteNonQueryAsync();
    }

    static async Task<int> ScalarAsync(SqlConnection connection, string sql, string pattern)
    {
        await using var command = new SqlCommand(sql, connection);
        command.CommandTimeout = 0;
        command.Parameters.Add("@pattern", SqlDbType.NVarChar, 256).Value = pattern;
        object result = await command.ExecuteScalarAsync();
        return Convert.ToInt32(result, CultureInfo.InvariantCulture);
    }

    static async Task BulkCopyAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        string table,
        DataTable data,
        int batchSize)
    {
        if (data.Rows.Count == 0)
            return;

        using var bulk = new SqlBulkCopy(connection, SqlBulkCopyOptions.TableLock | SqlBulkCopyOptions.CheckConstraints, transaction)
        {
            DestinationTableName = table,
            BatchSize = batchSize,
            BulkCopyTimeout = 0
        };

        foreach (DataColumn column in data.Columns)
        {
            if (column.ColumnName == "LocalSetIndex")
                continue;

            bulk.ColumnMappings.Add(column.ColumnName, column.ColumnName);
        }

        await bulk.WriteToServerAsync(data);
    }

    static (string ConnectionString, IConfiguration Configuration) ReadSettings()
    {
        IConfiguration configuration = BuildConfiguration();
        string connectionString = Environment.GetEnvironmentVariable("FC_DbConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
            connectionString = configuration.GetConnectionString("FC_DbConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("FC_DbConnection was not found.");

        string tokenKey = configuration["JWTSettings:FC_TokenKey"];
        if (string.IsNullOrWhiteSpace(tokenKey))
            throw new InvalidOperationException("JWTSettings:FC_TokenKey is not configured.");

        return (connectionString.Trim(), configuration);
    }

    static IConfiguration BuildConfiguration()
    {
        string webApiDirectory = FindWebApiDirectory();
        string environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Development";
        return new ConfigurationBuilder()
            .SetBasePath(webApiDirectory)
            .AddJsonFile("appsettings.json", optional: false)
            .AddJsonFile($"appsettings.{environment}.json", optional: true)
            .AddEnvironmentVariables()
            .Build();
    }

    static string FindWebApiDirectory()
    {
        foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            for (var directory = new DirectoryInfo(start); directory != null; directory = directory.Parent)
            {
                string direct = Path.Combine(directory.FullName, "KramarDev.FlashcardTrainer.WebAPI");
                if (File.Exists(Path.Combine(direct, "appsettings.json")))
                    return direct;

                string nested = Path.Combine(
                    directory.FullName,
                    "backend",
                    "KramarDev.FlashcardTrainer",
                    "KramarDev.FlashcardTrainer.WebAPI");
                if (File.Exists(Path.Combine(nested, "appsettings.json")))
                    return nested;
            }
        }

        throw new InvalidOperationException("Could not find KramarDev.FlashcardTrainer.WebAPI appsettings.json.");
    }

    static string PrepareConnectionString(string value)
    {
        var builder = new SqlConnectionStringBuilder(value);
        if (builder.PacketSize < 32767)
            builder.PacketSize = 32767;
        if (builder.ConnectTimeout < 30)
            builder.ConnectTimeout = 30;
        return builder.ConnectionString;
    }

    static void EnsureTextFitsDatabase()
    {
        if (MaxTextLength > ModelConstraints.CardFrontMaxLength || MaxTextLength > ModelConstraints.CardBackMaxLength)
        {
            throw new InvalidOperationException(
                "Generated card text is longer than the current card column limits.");
        }
    }

    static void EnsureWithinAccountLimit(int setsPerUser, int cardsPerSet)
    {
        if (setsPerUser == 0 || cardsPerSet == 0)
            return;

        const int maxCharactersPerCard = MaxTextLength * 2;
        long cards = (long)setsPerUser * cardsPerSet;
        if (cards > Constants.AccountCharacterLimit / maxCharactersPerCard)
        {
            throw new InvalidOperationException(
                "Requested sets and cards exceed the account character limit of "
                + Constants.AccountCharacterLimit.ToString("N0", CultureInfo.InvariantCulture)
                + ".");
        }
    }

    static string UserNameFor(string runToken, int index)
    {
        return "lt-"
            + runToken
            + "-"
            + index.ToString("D10", CultureInfo.InvariantCulture)
            + "@loadtest.invalid";
    }

    static string RandomText(Random random, char[] buffer, int ordinal)
    {
        int length = random.Next(MinTextLength, MaxTextLength + 1);
        int written = WriteOrdinal(buffer, ordinal);
        buffer[written++] = ' ';
        for (int index = written; index < length - 1; index++)
            buffer[index] = Alphabet[random.Next(Alphabet.Length)];

        buffer[length - 1] = Alphabet[0];
        return new string(buffer, 0, length);
    }

    static int WriteOrdinal(char[] buffer, int ordinal)
    {
        int start = 0;
        int value = ordinal;
        do
        {
            buffer[start++] = (char)('0' + (value % 10));
            value /= 10;
        }
        while (value > 0);

        Array.Reverse(buffer, 0, start);
        return start;
    }

    static DataTable CreateTable(params DataColumn[] columns)
    {
        var table = new DataTable { Locale = CultureInfo.InvariantCulture };
        table.Columns.AddRange(columns);
        return table;
    }

    static DataColumn Text(string name, int maxLength)
    {
        return new DataColumn(name, typeof(string)) { MaxLength = maxLength };
    }

    static DataColumn Bool(string name) => new(name, typeof(bool));

    static DataColumn Int(string name) => new(name, typeof(int));

    static DataColumn Long(string name) => new(name, typeof(long));

    static DataColumn Date(string name) => new(name, typeof(DateTime));

    sealed class FixedRoleStore : IUserRoleStore<IdentityUser>
    {
        public Task<IList<string>> GetRolesAsync(IdentityUser user, CancellationToken cancellationToken)
            => Task.FromResult<IList<string>>(new[] { Constants.UserRole });

        public Task<bool> IsInRoleAsync(IdentityUser user, string roleName, CancellationToken cancellationToken)
            => Task.FromResult(string.Equals(roleName, Constants.UserRole, StringComparison.OrdinalIgnoreCase));

        public Task AddToRoleAsync(IdentityUser user, string roleName, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task RemoveFromRoleAsync(IdentityUser user, string roleName, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<IList<IdentityUser>> GetUsersInRoleAsync(string roleName, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<string> GetUserIdAsync(IdentityUser user, CancellationToken cancellationToken)
            => Task.FromResult(user.Id);

        public Task<string> GetUserNameAsync(IdentityUser user, CancellationToken cancellationToken)
            => Task.FromResult(user.UserName);

        public Task SetUserNameAsync(IdentityUser user, string userName, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<string> GetNormalizedUserNameAsync(IdentityUser user, CancellationToken cancellationToken)
            => Task.FromResult(user.NormalizedUserName);

        public Task SetNormalizedUserNameAsync(IdentityUser user, string normalizedName, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<IdentityResult> CreateAsync(IdentityUser user, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<IdentityResult> UpdateAsync(IdentityUser user, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<IdentityResult> DeleteAsync(IdentityUser user, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<IdentityUser> FindByIdAsync(string userId, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<IdentityUser> FindByNameAsync(string normalizedUserName, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public void Dispose()
        {
        }
    }
}
