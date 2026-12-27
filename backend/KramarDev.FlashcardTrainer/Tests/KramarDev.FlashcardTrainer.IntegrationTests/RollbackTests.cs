using System.Reflection;
using KramarDev.FlashcardTrainer.BIZ.Core;
using KramarDev.FlashcardTrainer.IBIZ.Core.Dto;
using KramarDev.FlashcardTrainer.IDAL.Auth;
using KramarDev.FlashcardTrainer.IDAL.Learning;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace KramarDev.FlashcardTrainer.IntegrationTests;

// A change of a set touches several documents. If the last step fails, the steps before it must be undone.
public sealed class RollbackTests
{
    private readonly TestApp _app;

    public RollbackTests(TestApp app)
    {
        _app = app;
    }

    [Fact]
    public async Task RolledBackTransaction_UndoesChangesOfUserManager()
    {
        string email = $"{Guid.NewGuid():N}@example.com";
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;

        await using (AsyncServiceScope scope = _app.Services.CreateAsyncScope())
        {
            IAuthUnitOfWork unitOfWork = scope.ServiceProvider.GetRequiredService<IAuthUnitOfWork>();
            UserManager<IdentityUser> userManager =
                scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();

            await unitOfWork.BeginTransactionAsync(cancellationToken);
            IdentityResult result = await userManager.CreateAsync(
                new IdentityUser { UserName = email, Email = email }, TestApp.Password);
            Assert.True(result.Succeeded, result.ToString());
            await unitOfWork.RollbackAsync(cancellationToken);
        }

        Assert.Null(await _app.UseUserManagerAsync(userManager => userManager.FindByEmailAsync(email)));
    }

    [Theory]
    [InlineData("update")]
    [InlineData("import")]
    [InlineData("edit card")]
    public async Task FailedChange_LeavesSetAsItWas(string change)
    {
        using ApiUser user = await _app.SignInNewUserAsync();
        SetWithCardsDto set = await user.CreateSetAsync(
            "Animals", ApiUser.Card("owl", "сова"), ApiUser.Card("cat", "кот"));
        FullSetDto before = Assert.Single(await user.GetSetsAsync());

        await using AsyncServiceScope scope = _app.Services.CreateAsyncScope();
        SetsService service = new SetsService(
            FailingLastStep.Wrap(scope.ServiceProvider.GetRequiredService<ILearningUnitOfWork>()));
        CardDto owl = new CardDto { Id = set.Cards[0].Id, Front = "eagle", Back = "орёл" };
        CardDto dog = new CardDto { Front = "dog", Back = "собака" };
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;

        await Assert.ThrowsAsync<IOException>(() => change switch
        {
            // Changes one card, deletes one and adds one.
            "update" => service.CreateOrUpdateAsync(
                user.Email,
                new SetWithCardsDto { Id = set.Id, Name = "Birds", Cards = [owl, dog] },
                cancellationToken),
            "import" => service.ImportAsync(user.Email, set.Id, append: false, [dog], cancellationToken),
            "edit card" => service.UpdateCardSideAsync(
                user.Email, owl.Id, new UpdateCardSideDto { IsFrontSide = true, Text = "eagle" }, cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(change))
        });

        Assert.Equal(before, Assert.Single(await user.GetSetsAsync()));
        Assert.Equal(13, await user.GetUsedCharactersAsync());
        Assert.Equal(
            set.Cards.Select(card => (card.Id, card.Front, card.Back)),
            (await user.GetSetAsync(set.Id)).Cards.Select(card => (card.Id, card.Front, card.Back)));
    }

    // Passes all calls to the real database, except for the last step of a change: saving the set itself.
    // The proxy inherits from this class, so it cannot be sealed, as the analyzer requires of a private class.
    public class FailingLastStep : DispatchProxy
    {
        private object _target;

        public static ILearningUnitOfWork Wrap(ILearningUnitOfWork unitOfWork)
        {
            return Create(unitOfWork);
        }

        protected override object Invoke(MethodInfo targetMethod, object[] args)
        {
            if (targetMethod.Name is nameof(ISetsRepository.UpdateAsync) or nameof(ISetsRepository.RecordChangeAsync))
            {
                throw new IOException("The connection was lost.");
            }

            object result = targetMethod.Invoke(_target, BindingFlags.DoNotWrapExceptions, null, args, null);
            return result is ISetsRepository sets ? Create(sets) : result;
        }

        private static T Create<T>(T target)
        {
            T proxy = Create<T, FailingLastStep>();
            ((FailingLastStep)(object)proxy)._target = target;
            return proxy;
        }
    }
}
