using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection;
using Theseus.App.ViewModels;
using Theseus.Model.Persistence;

namespace Theseus.Tests.Performance;

/// <summary>
/// The stores a shell reads, made as slow as a busy disk while <see cref="Takes"/> is set, noting each read made on the
/// thread this was built on, which stands for the window's. It decides by where a read is made, so the machine's speed
/// does not matter. Also notes each file saved or added to on that thread, by any store, without slowing it.
/// </summary>
internal sealed class WatchedReads
{
    private const int CallsNamed = 6;
    private readonly int _window = Environment.CurrentManagedThreadId;

    /// <summary>How long each read takes; nothing is slowed or noted at zero.</summary>
    public TimeSpan Takes { get; set; }

    /// <summary>The reads made on the window's thread, as store and method, with what asked for it.</summary>
    public ConcurrentQueue<string> OnTheWindow { get; } = new();

    /// <summary>The files saved or added to on the window's thread, with what asked for it, while <see cref="NoteSaves"/> is held.</summary>
    public ConcurrentQueue<string> SavedOnTheWindow { get; } = new();

    /// <summary>Notes the saves every store makes on the window's thread, until disposed.</summary>
    public IDisposable NoteSaves()
    {
        SavedOnTheWindow.Clear();
        SaveMoves.Shared.Saving += Saving;

        return new Noting(() => SaveMoves.Shared.Saving -= Saving);
    }

    /// <summary>The store, watched.</summary>
    public TStore Over<TStore>(TStore store) where TStore : class
    {
        TStore watched = DispatchProxy.Create<TStore, WatchedStore<TStore>>();
        ((WatchedStore<TStore>)(object)watched).Watch(store, this);

        return watched;
    }

    private void Saving(string path)
    {
        if (Environment.CurrentManagedThreadId == _window)
        {
            SavedOnTheWindow.Enqueue($"{Path.GetFileName(path)}, asked for by {Asker()}");
        }
    }

    internal void Reading(string what)
    {
        if (Takes == TimeSpan.Zero)
        {
            return;
        }

        if (Environment.CurrentManagedThreadId == _window)
        {
            OnTheWindow.Enqueue($"{what}, asked for by {Asker()}");
        }

        Thread.Sleep(Takes);
    }

    // The app's own calls down to the read, the nearest first.
    private static string Asker()
    {
        string[] askers = [.. new StackTrace().GetFrames().Select(frame => frame.GetMethod())
            .Where(method => method?.DeclaringType?.Assembly == typeof(ShellViewModel).Assembly)
            .Select(method => $"{method!.DeclaringType!.Name}.{method.Name}").Take(CallsNamed)];

        return askers.Length == 0 ? "the test" : string.Join(" < ", askers);
    }

    private sealed class Noting(Action end) : IDisposable
    {
        public void Dispose() => end();
    }
}
