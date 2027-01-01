using Theseus.App.ViewModels;

namespace Theseus.Tests.Performance;

/// <summary>Runs the shell's background work, and says when none is left, so that a test need not wait to see whether more comes.</summary>
internal sealed class BackgroundWork
{
    private int _underWay;

    public bool IsUnderWay => Volatile.Read(ref _underWay) > 0;

    /// <summary>Runs this off the caller's thread.</summary>
    public async Task<T> Run<T>(BusyScope shown, Func<T> work)
    {
        Interlocked.Increment(ref _underWay);

        try
        {
            return await Task.Run(work);
        }
        finally
        {
            Interlocked.Decrement(ref _underWay);
        }
    }
}
