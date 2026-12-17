using Theseus.Model.Domain;
using Theseus.Model.Settings;

namespace Theseus.Model.Projects;

/// <summary>
/// A start, sorted into what may start and what its project holds back: a closed project starts nothing until it is
/// reopened, and a stopped or stopping one nothing the owner did not start himself, with Start the project or a card's own
/// Start. Every launch passes this; a session's hand-in to a live card is refused by the same rule where it is asked.
/// </summary>
public sealed class StartsHeldBack
{
    /// <summary>Sorts a start.</summary>
    /// <param name="settings">Where closures, stops and run states are kept.</param>
    /// <param name="asked">The cards asked to start.</param>
    /// <param name="byOwner">Whether the owner asked for it himself, on a card or a project, rather than a session, a duty or Theseus.</param>
    /// <param name="projectTitle">A project's title, by name.</param>
    public StartsHeldBack(TheseusSettings settings, IReadOnlyList<Workstream> asked, bool byOwner, Func<string, string> projectTitle)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(asked);
        ArgumentNullException.ThrowIfNull(projectTitle);

        HeldCard hold = new HeldCard(settings);
        List<Workstream> closed = [.. asked.Where(workstream => ProjectClosures.Holds(settings, workstream))];
        List<Workstream> stopped = byOwner ? [] : [.. asked.Except(closed).Where(workstream => hold.HoldsProject(workstream.Project))];

        Held = [.. closed, .. stopped];
        Free = [.. asked.Except(Held)];
        Said = Held.Count == 0 ? null : string.Join(" ", new[]
        {
            closed.Count == 0 ? null : $"Not started: {Titles(closed)}. Its project is closed: reopen it from Archived on the board first.",
            stopped.Count == 0 ? null
                : $"Not started: {Titles(stopped)}. {string.Join(", ", stopped.Select(workstream => projectTitle(workstream.Project!)).Distinct(StringComparer.Ordinal))} "
                  + $"is stopped, so it waits: only you start it, with {ProjectStanding.LetItRun} or its own Start.",
        }.OfType<string>());
    }

    /// <summary>The cards that may start, in the order asked.</summary>
    public IReadOnlyList<Workstream> Free { get; }

    /// <summary>The cards their project holds back.</summary>
    public IReadOnlyList<Workstream> Held { get; }

    /// <summary>What the start says of the cards held back, naming each and how to release it; null when none is.</summary>
    public string? Said { get; }

    private static string Titles(IEnumerable<Workstream> workstreams) => string.Join(", ", workstreams.Select(workstream => workstream.Title));
}
