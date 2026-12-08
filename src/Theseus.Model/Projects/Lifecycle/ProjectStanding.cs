using System.Globalization;
using Theseus.Model.Settings;

namespace Theseus.Model.Projects;

/// <summary>
/// Whether a project runs, is stopping or is stopped, as its card, its tab and All projects say it, and the sentence a
/// command it holds gives where it was pressed. A project is stopped by Stop the project, or while it keeps a run state;
/// it is stopping while any session its run state names is still handing over.
/// </summary>
public sealed class ProjectStanding
{
    /// <summary>The button that lets a stopped project run again: Start the project.</summary>
    public const string LetItRun = "Let it run";

    /// <summary>Works out a project's standing.</summary>
    /// <param name="settings">Where stops and run states are kept.</param>
    /// <param name="name">The project's name.</param>
    /// <param name="title">Its title, for the sentence.</param>
    /// <param name="hasSession">Whether a card, by key, has a session now.</param>
    /// <param name="now">The time now, so a stop in an earlier year gives its year.</param>
    public ProjectStanding(TheseusSettings settings, string name, string title, Func<string, bool> hasSession, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(hasSession);

        Title = title;
        IReadOnlyList<string>? runState = settings.ProjectRunStates
            .FirstOrDefault(entry => string.Equals(entry.Key, name, StringComparison.OrdinalIgnoreCase)).Value;
        bool stopped = ProjectStops.IsStopped(settings, name);

        if (!stopped && runState is null)
        {
            Kind = ProjectStandingKind.Running;

            return;
        }

        Since = stopped ? ProjectStops.Of(settings, name)!.StoppedUtc : null;
        Sessions = runState?.Count ?? 0;
        StillToEnd = runState?.Count(hasSession) ?? 0;
        Kind = StillToEnd > 0 ? ProjectStandingKind.Stopping : ProjectStandingKind.Stopped;
        _sinceText = Since is { } since ? $" since {Day(since, now)}" : string.Empty;
    }

    private readonly string _sinceText = string.Empty;

    /// <summary>Which standing.</summary>
    public ProjectStandingKind Kind { get; }

    /// <summary>The project's title.</summary>
    public string Title { get; }

    /// <summary>When the owner stopped it, or null when only its run state says it is stopped.</summary>
    public DateTimeOffset? Since { get; }

    /// <summary>How many sessions the stop asked to end.</summary>
    public int Sessions { get; }

    /// <summary>How many of those are still handing over.</summary>
    public int StillToEnd { get; }

    /// <summary>Whether it is stopping or stopped, so it holds what would start its cards.</summary>
    public bool IsHeld => Kind != ProjectStandingKind.Running;

    /// <summary>What its card, tab and All projects row say: "Stopped since 6 Dec", "Stopping: 2 of 3 sessions still to end", or nothing.</summary>
    public string Line => Kind switch
    {
        ProjectStandingKind.Stopping => $"Stopping: {StillToEnd} of {Sessions} sessions still to end",
        ProjectStandingKind.Stopped => $"Stopped{_sinceText}",
        _ => string.Empty,
    };

    /// <summary>What a command it holds says where it was pressed, naming the project and how to release it.</summary>
    public string Hold => Kind switch
    {
        ProjectStandingKind.Stopping => $"{Title} is stopping: {StillToEnd} of {Sessions} sessions still to end.",
        ProjectStandingKind.Stopped => $"{Title} is stopped{_sinceText}: {LetItRun} to start it again.",
        _ => string.Empty,
    };

    private static string Day(DateTimeOffset when, DateTimeOffset now)
    {
        DateTimeOffset local = when.ToLocalTime();

        return local.ToString(local.Year == now.ToLocalTime().Year ? "d MMM" : "d MMM yyyy", CultureInfo.InvariantCulture);
    }
}
