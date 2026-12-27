using KramarDev.FlashcardTrainer.IDAL.Learning;
using Microsoft.AspNetCore.Identity;

namespace KramarDev.FlashcardTrainer.BIZ.Core;

public sealed class AccountService : IAccountService
{
    private readonly IAuthUnitOfWork _auth;
    private readonly ILearningUnitOfWork _learning;
    private readonly UserManager<IdentityUser> _userManager;
    private readonly UserTokenRevocationStore _revocations;

    public AccountService(
        IAuthUnitOfWork auth,
        ILearningUnitOfWork learning,
        UserManager<IdentityUser> userManager,
        UserTokenRevocationStore revocations)
    {
        _auth = auth;
        _learning = learning;
        _userManager = userManager;
        _revocations = revocations;
    }

    // The two databases have no common transaction, so the account goes last:
    // if the deletion fails halfway, the user can still sign in and repeat it.
    public async Task DeleteAsync(string userName, CT cancellationToken)
    {
        await _learning.Accounts.DeleteAsync(userName, cancellationToken);

        IdentityUser user = await _userManager.FindByNameAsync(userName);
        if (user == null)
        {
            return;
        }

        await _auth.BeginTransactionAsync(CancellationToken.None);

        try
        {
            DateTime revokedAt = await UserTokenRevocationStore.PersistRevocationAsync(
                _auth.TokenRevocations,
                user.Id,
                CancellationToken.None);

            IdentityResult result = await _userManager.DeleteAsync(user);
            if (!result.Succeeded)
            {
                throw new InvalidOperationException($"The account was not deleted: {result}.");
            }

            await _auth.SaveChangesAsync(CancellationToken.None);
            await _auth.CommitAsync(CancellationToken.None);

            _revocations.RememberCommitted(user.Id, revokedAt);
        }
        finally
        {
            await _auth.RollbackAsync(CancellationToken.None);
        }
    }
}
