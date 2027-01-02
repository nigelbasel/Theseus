using System.Runtime.ExceptionServices;

namespace Theseus.Tests.Persistence;

/// <summary>
/// A save run on a thread of its own, so a test can hold the file until the save is blocked on it, however long the save's
/// own disk writes took to get there: a hold timed from before the save began can end while the save is still flushing.
/// </summary>
internal sealed class SaveOnItsOwnThread
{
    private static readonly TimeSpan GivesUpAfter = TimeSpan.FromSeconds(30);
    private readonly Thread _thread;
    private Exception? _failure;

    private SaveOnItsOwnThread(Action save, SynchronizationContext? context)
    {
        _thread = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(context);
            try
            {
                save();
            }
            catch (Exception exception)
            {
                _failure = exception;
            }
        }) { IsBackground = true };
        _thread.Start();
    }

    /// <summary>Starts <paramref name="save"/>, with <paramref name="context"/> as its thread's synchronisation context.</summary>
    public static SaveOnItsOwnThread Start(Action save, SynchronizationContext? context = null) => new(save, context);

    /// <summary>
    /// Returns once the save is waiting, for its turn or between retries, and not writing; throws what the save threw, or
    /// says so, when it ended without ever waiting.
    /// </summary>
    public void WaitUntilBlocked()
    {
        if (!SpinWait.SpinUntil(() => (_thread.ThreadState & ThreadState.WaitSleepJoin) != 0 || !_thread.IsAlive, GivesUpAfter))
        {
            throw new AssertionException($"The save was not blocked within {GivesUpAfter.TotalSeconds} s");
        }

        if (_thread.Join(TimeSpan.Zero))
        {
            ThrowTheSavesFailure();

            throw new AssertionException("The save ended without ever waiting on the file");
        }
    }

    /// <summary>Waits for the save to end, and throws what it threw.</summary>
    public void Join()
    {
        if (!_thread.Join(GivesUpAfter))
        {
            throw new AssertionException($"The save did not end within {GivesUpAfter.TotalSeconds} s");
        }

        ThrowTheSavesFailure();
    }

    private void ThrowTheSavesFailure()
    {
        if (_failure is not null)
        {
            ExceptionDispatchInfo.Capture(_failure).Throw();
        }
    }
}
