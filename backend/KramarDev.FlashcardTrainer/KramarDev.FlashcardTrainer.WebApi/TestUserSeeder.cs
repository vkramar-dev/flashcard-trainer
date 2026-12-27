using Microsoft.AspNetCore.Identity;

namespace KramarDev.FlashcardTrainer.WebApi;

// Creates the users from the TestUsers setting. The end-to-end tests sign in with them.
internal static class TestUserSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        IConfigurationSection[] entries = services.GetRequiredService<IConfiguration>()
            .GetSection("TestUsers")
            .GetChildren()
            .ToArray();

        if (entries.Length == 0)
        {
            throw new InvalidOperationException("TestUsers was not found.");
        }

        UserManager<IdentityUser> userManager = services.GetRequiredService<UserManager<IdentityUser>>();

        foreach (IConfigurationSection entry in entries)
        {
            string email = entry["Email"];
            string password = entry["Password"];

            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            {
                throw new InvalidOperationException($"{entry.Path} must contain Email and Password.");
            }

            if (await userManager.FindByEmailAsync(email) != null)
            {
                continue;
            }

            IdentityUser user = new IdentityUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true
            };

            // Also checks the email and the password.
            IdentityResult result = await userManager.CreateAsync(user, password);
            if (!result.Succeeded)
            {
                string errors = string.Join(", ", result.Errors.Select(error => error.Code));
                throw new InvalidOperationException($"{entry.Path} was not created: {errors}.");
            }
        }
    }
}
