namespace Theseus.App.ViewModels;

/// <summary>Carries out presses in the background, each once: pressing the same thing again while it is under way does nothing.</summary>
/// <param name="offThread">Runs work off the window's thread, saying what it does, and applies what it returns on it.</param>
/// <param name="log">Where a press that failed is logged.</param>
public sealed class PressesOnce(Func<string, Func<Action>, Task> offThread, BackgroundLog log)
{
    private readonly HashSet<string> _underWay = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Carries out a press.</summary>
    /// <param name="press">What was pressed, and on what.</param>
    /// <param name="what">What to show while it is under way.</param>
    /// <param name="work">The work, which gives back what to do on the window's thread.</param>
    /// <param name="failed">Told why, on the window's thread, when the work fails.</param>
    /// <returns>When it is done; at once when it was already under way.</returns>
    public async Task Run(string press, string what, Func<Action> work, Action<string> failed)
    {
        ArgumentNullException.ThrowIfNull(work);
        ArgumentNullException.ThrowIfNull(failed);

        if (!_underWay.Add(press))
        {
            return;
        }

        try
        {
            await offThread(what, () => Carried(press, work, failed));
        }
        finally
        {
            _underWay.Remove(press);
        }
    }

    private Action Carried(string press, Func<Action> work, Action<string> failed)
    {
        try
        {
            Action done = work();

            return () => Applied(press, done, failed);
        }
        catch (Exception failure) when (failure is not OutOfMemoryException)
        {
            return () => Failed(press, failure, failed);
        }
    }

    private void Applied(string press, Action done, Action<string> failed)
    {
        try
        {
            done();
        }
        catch (Exception failure) when (failure is not OutOfMemoryException)
        {
            Failed(press, failure, failed);
        }
    }

    private void Failed(string press, Exception failure, Action<string> failed)
    {
        log.Error(failure, "{Press} failed", [press]);
        failed(failure.Message);
    }
}
