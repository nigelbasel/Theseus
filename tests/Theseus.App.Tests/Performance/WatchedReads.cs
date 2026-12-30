using System.Collections.Concurrent;
using System.Reflection;

namespace Theseus.Tests.Performance;

/// <summary>
/// The stores a shell reads, made as slow as a busy disk while <see cref="Takes"/> is set, noting each read made on the
/// thread this was built on, which stands for the window's. It decides by where a read is made, so the machine's speed
/// does not matter.
/// </summary>
internal sealed class WatchedReads
{
    private readonly int _window = Environment.CurrentManagedThreadId;

    /// <summary>How long each read takes; nothing is slowed or noted at zero.</summary>
    public TimeSpan Takes { get; set; }

    /// <summary>The reads made on the window's thread, as store and method.</summary>
    public ConcurrentQueue<string> OnTheWindow { get; } = new();

    /// <summary>The store, watched.</summary>
    public TStore Over<TStore>(TStore store) where TStore : class
    {
        TStore watched = DispatchProxy.Create<TStore, WatchedStore<TStore>>();
        ((WatchedStore<TStore>)(object)watched).Watch(store, this);

        return watched;
    }

    internal void Reading(string what)
    {
        if (Takes == TimeSpan.Zero)
        {
            return;
        }

        if (Environment.CurrentManagedThreadId == _window)
        {
            OnTheWindow.Enqueue(what);
        }

        Thread.Sleep(Takes);
    }
}
