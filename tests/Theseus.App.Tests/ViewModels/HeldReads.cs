using Theseus.App.ViewModels;

namespace Theseus.Tests.ViewModels;

/// <summary>Background work held until the test lets it run, as a slow disk would hold it.</summary>
internal sealed class HeldReads
{
    private readonly Queue<(Func<Action> Read, TaskCompletionSource<Action> Landing)> _waiting = [];

    /// <summary>How many wait.</summary>
    public int Waiting => _waiting.Count;

    /// <summary>What the shell is given to run its background work with.</summary>
    public Task<Action> Run(BusyScope shown, Func<Action> read)
    {
        TaskCompletionSource<Action> landing = new();
        _waiting.Enqueue((read, landing));

        return landing.Task;
    }

    /// <summary>Runs what was asked for first.</summary>
    public void LandOne()
    {
        (Func<Action> read, TaskCompletionSource<Action> landing) = _waiting.Dequeue();
        landing.SetResult(read());
    }

    /// <summary>Runs all that waits, and what that asks for in turn.</summary>
    public void LandAll()
    {
        while (_waiting.TryDequeue(out (Func<Action> Read, TaskCompletionSource<Action> Landing) next))
        {
            next.Landing.SetResult(next.Read());
        }
    }
}
