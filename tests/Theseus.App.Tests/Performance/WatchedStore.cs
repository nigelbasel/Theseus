using System.Reflection;
using System.Runtime.ExceptionServices;

namespace Theseus.Tests.Performance;

/// <summary>A store that tells <see cref="WatchedReads"/> of each call that reads, then passes every call on.</summary>
/// <typeparam name="TStore">The store's interface.</typeparam>
internal class WatchedStore<TStore> : DispatchProxy
    where TStore : class
{
    private static readonly string[] Reads =
        ["Read", "ReadAll", "TryRead", "Keys", "NextOrder", "IsCurrent", "Waiting", "Pending", "Handed", "Delivered", "HasExpired", "Runs", "StartedAgain"];

    private TStore _store = null!;
    private WatchedReads _watch = null!;

    public void Watch(TStore store, WatchedReads watch)
    {
        _store = store;
        _watch = watch;
    }

    protected override object? Invoke(MethodInfo? called, object?[]? with)
    {
        ArgumentNullException.ThrowIfNull(called);

        if (Reads.Contains(called.Name))
        {
            _watch.Reading($"{typeof(TStore).Name}.{called.Name}");
        }

        try
        {
            return called.Invoke(_store, with);
        }
        catch (TargetInvocationException thrown) when (thrown.InnerException is { } inner)
        {
            ExceptionDispatchInfo.Throw(inner);

            throw;
        }
    }
}
