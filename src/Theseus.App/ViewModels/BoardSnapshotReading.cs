using Theseus.Model.Domain;
using Theseus.Model.Projects;
using Theseus.Model.Stopping;

namespace Theseus.App.ViewModels;

/// <summary>
/// The board as sessions are told it: the shown cards taken as they stand on the window's thread, and the cards not
/// shown, whose handover notes are found when it is read, on any thread.
/// </summary>
public sealed class BoardSnapshotReading
{
    private readonly IReadOnlyList<BoardSnapshotCard> _shown;
    private readonly IReadOnlyList<Workstream> _hidden;
    private readonly DateTimeOffset _taken;

    /// <summary>
    /// Takes the shown cards with their handover notes, empty where not known, and every workstream the board holds, each
    /// placed in its project by <paramref name="memberOf"/> as the shown cards are.
    /// </summary>
    public BoardSnapshotReading(IReadOnlyDictionary<WorkstreamCardViewModel, string> handoffs, IEnumerable<Workstream> all,
        Func<Workstream, string?> writerProject, Func<string, ProjectMember?> memberOf, DateTimeOffset taken)
    {
        HashSet<string> shown = handoffs.Keys.Select(card => card.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        _shown =
        [
            .. handoffs.Select(entry => new BoardSnapshotCard(entry.Key.Workstream, entry.Value,
                entry.Key.Lifecycle, entry.Key.IsLive, entry.Key.IsInLastStage, entry.Key.LastStartedUtc, entry.Key.LastRunCrashed)
            {
                StopLine = entry.Key.StopReason?.Line,
                ProjectOfRole = entry.Key.Workstream.Role == WorkstreamRole.ScenarioWriter ? writerProject(entry.Key.Workstream) : null,
            }),
        ];
        _hidden = [.. all.Where(workstream => !shown.Contains(workstream.Key)).Select(workstream =>
            workstream.Project is null && memberOf(workstream.Key) is { } member
                ? workstream with { Project = member.Project, Slug = member.Slug }
                : workstream)];
        _taken = taken;
    }

    /// <summary>The whole snapshot, with the handover notes not known yet found now.</summary>
    public BoardSnapshot Read() => new(
    [
        .. _shown.Select(card => card.Handoff.Length == 0 ? card with { Handoff = HandoffPath.For(card.Workstream) } : card),
        .. _hidden.Select(workstream => new BoardSnapshotCard(workstream, HandoffPath.For(workstream), SessionLifecycle.NotStarted, false, false, null, false)),
    ],
    _taken)
    {
        ShowsArchive = !_shown.Any(card => !card.Workstream.IsArchived) && _hidden.Any(workstream => !workstream.IsArchived),
    };
}
