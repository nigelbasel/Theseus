using System.Reflection;
using System.Runtime.ExceptionServices;

namespace Theseus.Tests.Performance;

/// <summary>A store that tells <see cref="WatchedReads"/> of each call that may read, then passes every call on.</summary>
/// <typeparam name="TStore">The store's interface.</typeparam>
internal class WatchedStore<TStore> : DispatchProxy
    where TStore : class
{
    // Every other call is taken to read, so that one added later is watched. A write of a stop request reads what it replaces.
    private static readonly string[] OnlyWrites = ["Append", "AppendEnd", "ISessionPlanFiles.Write", "Delete", "Cancel", "Retire", "PathFor", "get_ActiveCards", "set_ActiveCards"];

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

        string what = $"{typeof(TStore).Name}.{called.Name}";

        if (!OnlyWrites.Contains(called.Name) && !OnlyWrites.Contains(what))
        {
            _watch.Reading(what);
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
