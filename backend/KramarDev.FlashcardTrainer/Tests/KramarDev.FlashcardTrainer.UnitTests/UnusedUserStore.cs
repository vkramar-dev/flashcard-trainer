using System.Reflection;

namespace KramarDev.FlashcardTrainer.UnitTests;

// UserManager requires a store, but every method used by the tests is overridden.
// DispatchProxy needs this type to be public and not sealed.
public class UnusedUserStore : DispatchProxy
{
    protected override object Invoke(MethodInfo targetMethod, object[] args)
    {
        return targetMethod.Name == nameof(IDisposable.Dispose)
            ? null
            : throw new NotSupportedException(targetMethod.Name);
    }
}
