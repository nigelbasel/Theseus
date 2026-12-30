namespace Theseus.App.ViewModels;

/// <summary>Background work nobody waits for: when it fails, the user is told what failed.</summary>
/// <param name="read">Runs work in the background, with a busy line naming it.</param>
/// <param name="fail">Tells the user, and logs it.</param>
public sealed class UnwatchedReads(Func<string, Func<Action>, Task> read, Action<string, Exception> fail)
{
    /// <summary>Runs <paramref name="work"/> in the background, and what it returns on the window's thread.</summary>
    public async Task Run(string what, Func<Action> work)
    {
        try
        {
            await read(what, work);
        }
        catch (Exception failure) when (failure is not OutOfMemoryException)
        {
            fail($"{what.TrimEnd('…')} failed: {failure.Message}", failure);
        }
    }
}
