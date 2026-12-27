using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace KramarDev.FlashcardTrainer.DAL.Auth.Database;

// Used only by "dotnet ef". From the folder of this project:
// dotnet ef migrations add <Name> -o Database/Migrations
internal sealed class AuthDbContextFactory : IDesignTimeDbContextFactory<AuthDbContext>
{
    public AuthDbContext CreateDbContext(string[] args)
    {
        // Adding a migration compares the model with the snapshot and needs no database.
        return new AuthDbContext(new DbContextOptionsBuilder<AuthDbContext>().UseSqlServer().Options);
    }
}
