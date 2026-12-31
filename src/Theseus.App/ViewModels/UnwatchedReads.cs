namespace Theseus.App.ViewModels;

/// <summary>Background work nobody waits for: when it fails, the user is told what failed.</summary>
/// <param name="read">Runs work in the background, with a busy line naming it.</param>
/// <param name="fail">Tells the user, and logs it.</param>
public sealed class UnwatchedReads(Func<string, Func<Action>, Task> read, Action<string, Exception> fail)
{
    /// <summary>Runs <paramref name="work"/> in the background, and what it returns on the window's thread.</summary>
    public Task Run(string what, Func<Action> work) => Told(what, () => read(what, work));

    /// <summary>
    /// Runs <paramref name="first"/>, then what <paramref name="next"/> makes on the window's thread once the first has landed.
    /// When the first fails there is no next, so nothing is done with what an older read said.
    /// </summary>
    public Task Run(string what, Func<Action> first, Func<Func<Action>> next)
    {
        ArgumentNullException.ThrowIfNull(next);

        return Told(what, async () =>
        {
            await read(what, first);
            await read(what, next());
        });
    }

    private async Task Told(string what, Func<Task> work)
    {
        try
        {
            await work();
        }
        catch (Exception failure) when (failure is not OutOfMemoryException)
        {
            fail($"{what.TrimEnd('…')} failed: {failure.Message}", failure);
        }
    }
}
