using Theseus.Model.Domain;
using Theseus.Model.Projects;
using Theseus.Model.Settings;

namespace Theseus.Model.Launching;

/// <summary>
/// Whether a card asked to start can still start once its worktrees are made: the start's own checks, asked again of
/// the card as it is now.
/// </summary>
/// <param name="settings">The settings now, which say which projects are closed.</param>
public sealed class StartRecheck(Func<TheseusSettings> settings)
{
    /// <summary>Why the card can no longer start, or null when it still can.</summary>
    /// <param name="now">The card as the board holds it now; null when it is no longer on the board.</param>
    /// <param name="live">Whether it is running now.</param>
    public string? WhyNotNow(Workstream? now, bool live) =>
        now is null ? "it is no longer on the board"
        : live ? "it is already running"
        : now.IsArchived ? "it was archived"
        : ProjectClosures.Holds(settings(), now) ? "its project was closed"
        : FlaggedStart.Among([now]).Count > 0 ? "it was paused or blocked meanwhile"
        : null;
}
