using KramarDev.FlashcardTrainer.TestDataGenerator;
using LoadTestEngine;

try
{
    GeneratedUser[] users = await DataGenerator.GenerateUsersWithSetsAndCardsAsync(1_000, 1, 120);
    string[] userTokens = users.Select(x => x.Token).ToArray();

    TestScenario<string>[] scenarios = [CreateScenario_1(), CreateScenario_2(), CreateScenario_3()];

    var result = await LoadTestRunner.RunAsync<string>(userTokens, 20, 60, scenarios);
}
finally
{
    Console.WriteLine($"Cleaned: {await DataGenerator.ClearAllTestUsersAndTheirDataAsync()}");
}

static TestScenario<string> CreateScenario_1()
{
    return new TestScenario<string>("scenario 1", 1, (token) => {
        // 1. To start test.
        // 2. To iterate through cards and answer one by one
        // 3. To look at the statistics
        return Task.CompletedTask;
    });
}

static TestScenario<string> CreateScenario_2()
{
    return new TestScenario<string>("scenario 2", 1, (token) => {
        // 1. To start test.
        // 2. To iterate through cards and answer one by one until #7
        return Task.CompletedTask;
    });
}

static TestScenario<string> CreateScenario_3()
{
    return new TestScenario<string>("scenario 3", 1, (token) => {
        // 1. To start test.
        // 2. To iterate through cards and answer one by one
        // 3. To go settings
        return Task.CompletedTask;
    });
}