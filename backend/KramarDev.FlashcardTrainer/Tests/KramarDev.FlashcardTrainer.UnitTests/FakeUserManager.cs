using System.Reflection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;

namespace KramarDev.FlashcardTrainer.UnitTests;

// Holds at most one account.
internal sealed class FakeUserManager : UserManager<IdentityUser>
{
    public const string ValidToken = "valid+token/==";

    public FakeUserManager()
        : base(
            DispatchProxy.Create<IUserStore<IdentityUser>, UnusedUserStore>(),
            null,
            null,
            null,
            null,
            new UpperInvariantLookupNormalizer(),
            null,
            null,
            NullLogger<UserManager<IdentityUser>>.Instance)
    {
    }

    public IdentityUser User { get; set; }

    public string Password { get; set; } = "old-password";

    public List<string> Roles { get; } = [];

    public IdentityResult CreateResult { get; set; } = IdentityResult.Success;

    public IdentityResult AddToRoleResult { get; set; } = IdentityResult.Success;

    public override Task<IdentityUser> FindByEmailAsync(string email)
    {
        return Task.FromResult(email == User?.Email ? User : null);
    }

    public override Task<IdentityUser> FindByNameAsync(string userName)
    {
        return Task.FromResult(userName == User?.UserName ? User : null);
    }

    public override Task<bool> HasPasswordAsync(IdentityUser user)
    {
        return Task.FromResult(Password != null);
    }

    public override Task<string> GeneratePasswordResetTokenAsync(IdentityUser user)
    {
        return Task.FromResult(ValidToken);
    }

    public override Task<IdentityResult> ResetPasswordAsync(
        IdentityUser user,
        string token,
        string newPassword)
    {
        if (token != ValidToken)
        {
            return Task.FromResult(IdentityResult.Failed());
        }

        Password = newPassword;
        return Task.FromResult(IdentityResult.Success);
    }

    public override Task<IdentityResult> CreateAsync(IdentityUser user, string password)
    {
        if (CreateResult.Succeeded)
        {
            User = user;
            Password = password;
        }

        return Task.FromResult(CreateResult);
    }

    public override Task<IdentityResult> AddToRoleAsync(IdentityUser user, string role)
    {
        if (AddToRoleResult.Succeeded)
        {
            Roles.Add(role);
        }

        return Task.FromResult(AddToRoleResult);
    }

    public override Task<IList<string>> GetRolesAsync(IdentityUser user)
    {
        return Task.FromResult<IList<string>>(Roles);
    }
}
