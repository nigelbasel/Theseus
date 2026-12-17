using Theseus.Model.Projects;
using Theseus.Model.Settings;

namespace Theseus.App.ViewModels;

/// <summary>
/// Each stopped or stopping project's cards whose sessions have not yet ended, with why and Stop now, from what the
/// refresh already knows of each card. It asks nothing of a session: listing is all it does.
/// </summary>
/// <param name="members">A project's live cards: those its file names and the others that carry its name.</param>
/// <param name="startedUtc">When a card's session started, or null while it has none.</param>
/// <param name="stopNow">Stop now on a card: asks again, cutting its turn or its wait short.</param>
public sealed class ProjectUnstoppedCards(Func<ProjectCardViewModel, IEnumerable<WorkstreamCardViewModel>> members,
    Func<WorkstreamCardViewModel, DateTimeOffset?> startedUtc, Action<WorkstreamCardViewModel> stopNow)
{
    /// <summary>Lists each project's cards not yet stopped; none for a project that runs.</summary>
    public void Refresh(IReadOnlyList<ProjectCardViewModel> projects, TheseusSettings settings)
    {
        ArgumentNullException.ThrowIfNull(projects);
        ArgumentNullException.ThrowIfNull(settings);

        HeldCard hold = new HeldCard(settings);

        foreach (ProjectCardViewModel project in projects)
        {
            ProjectStopping? stop = ProjectStops.Of(settings, project.Name);

            project.Unstopped = hold.HoldsProject(project.Name)
                ? [.. members(project).Where(card => !StartedByOwnerSince(card, stop))
                    .Select(card => (Card: card, Unstopped: new UnstoppedCard(card.Key, card.Title, card.Lifecycle, card.Run.StopStage)))
                    .Where(each => each.Unstopped.Why is not null)
                    .Select(each => new UnstoppedCardViewModel(each.Unstopped, () => stopNow(each.Card)))]
                : [];
        }
    }

    // Only the owner starts a card of a stopped project, so one the stop does not cover, with no stop of its own and no
    // session from before the stop, is his to run.
    private bool StartedByOwnerSince(WorkstreamCardViewModel card, ProjectStopping? stop) =>
        stop is not null && card.Run.StopStage is null && !stop.StillToAsk.Contains(card.Key, StringComparer.OrdinalIgnoreCase)
        && (startedUtc(card) is not { } started || started >= stop.StoppedUtc);
}
