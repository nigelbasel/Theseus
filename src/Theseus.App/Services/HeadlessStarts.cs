using Theseus.Model.Running;

namespace Theseus.App.Services;

/// <summary>
/// Says a headless start that opened no session as a tab's is said. The runner reports on its own threads, after the start
/// was answered, so each report is passed on to the window's.
/// </summary>
/// <param name="lost">Says that a card's start opened no session, and why.</param>
/// <param name="ended">Told a run whose start did not fail, once it ended.</param>
/// <param name="post">Runs work on the window's thread.</param>
public sealed class HeadlessStarts(Action<string, string> lost, Action<RunRecord> ended, Action<Action> post)
{
    /// <summary>The runner would not run a card it had taken.</summary>
    public void Refused(string key, string why) => post(() => lost(key, why));

    /// <summary>A card's run ended.</summary>
    public void Ended(RunRecord run)
    {
        if (run.WhyNotStarted is { } why)
        {
            post(() => lost(run.Workstream, why));
        }
        else
        {
            post(() => ended(run));
        }
    }
}
