using Theseus.Model.Domain;
using Theseus.Model.Settings;

namespace Theseus.Model.Projects;

/// <summary>What holds a card from the settings: whether its waits are held, and when its stop was asked.</summary>
public sealed class HeldCard(TheseusSettings settings)
{
    /// <summary>
    /// Whether what it waits on the owner for is held: it is paused, blocked, archived or stopped by the owner, or its
    /// project is stopped or stopping. Its waits come back when it runs again.
    /// </summary>
    public bool HoldsWaitsOf(Workstream workstream) =>
        workstream is { IsPaused: true } or { IsBlocked: true } or { IsArchived: true }
        || settings.CardsStoppedByOwner.Contains(workstream.Key, StringComparer.OrdinalIgnoreCase)
        || HoldsProject(workstream.Project);

    /// <summary>Whether a project holds what would start its cards: it is stopped, or stopping while it keeps a run state.</summary>
    public bool HoldsProject(string? project) =>
        ProjectStops.IsStopped(settings, project)
        || (project is not null && settings.ProjectRunStates.Keys.Contains(project, StringComparer.OrdinalIgnoreCase));

    /// <summary>
    /// When the stop of a live session was asked: kept once known, its own stop's time, or its project's stop's time when
    /// the project stopped it. Null once the session has gone, or when no stop was asked.
    /// </summary>
    public DateTimeOffset? StopAskedAt(Workstream workstream, bool isLive, bool isStopping, DateTimeOffset? known, DateTimeOffset now) =>
        !isLive ? null
        : known ?? (isStopping ? now
            : StoppedWithItsProject(workstream) ? ProjectStops.Of(settings, workstream.Project!)?.StoppedUtc ?? now : null);

    private bool StoppedWithItsProject(Workstream workstream) =>
        workstream.Project is { } project
        && settings.ProjectRunStates.GetValueOrDefault(project)?.Contains(workstream.Key, StringComparer.OrdinalIgnoreCase) == true;
}
