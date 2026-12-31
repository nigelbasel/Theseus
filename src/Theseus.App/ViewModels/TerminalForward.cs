using Theseus.App.Services;

namespace Theseus.App.ViewModels;

/// <summary>
/// Brings a session's terminal to the front in the background, since finding its window and tab asks each terminal in turn.
/// A second press for the same session does nothing until the first is done.
/// </summary>
public sealed class TerminalForward(Func<int, string?, FocusOutcome> focus, Func<string, Func<Action>, Task> offThread)
{
    private readonly HashSet<string> _underWay = new(StringComparer.Ordinal);

    /// <summary>Brings the terminal of a process forward, on its tab, then says what that achieved.</summary>
    /// <param name="processId">The session's process, or 0 when it has none yet.</param>
    /// <param name="tab">The title of its tab.</param>
    /// <param name="title">What the user calls it.</param>
    /// <param name="said">Takes the outcome, on the window's thread.</param>
    public async Task Bring(int processId, string? tab, string title, Action<FocusOutcome> said)
    {
        if (!_underWay.Add(title))
        {
            return;
        }

        try
        {
            await offThread($"Going to {title}'s terminal…", () =>
            {
                FocusOutcome outcome = focus(processId, tab);

                return () => said(outcome);
            });
        }
        finally
        {
            _underWay.Remove(title);
        }
    }
}
