using Theseus.Model.Projects;
using Theseus.Model.Settings;

namespace Theseus.App.ViewModels;

/// <summary>
/// Each stopped or stopping project's cards whose sessions have not yet ended, with why and Stop now, from what the
/// refresh already knows of each card. It asks nothing of a session: listing is all it does.
/// </summary>
/// <param name="members">A project's cards: those its file names and the others that carry its name.</param>
/// <param name="stopNow">Stop now on a card: asks again, cutting its turn or its wait short.</param>
public sealed class ProjectUnstoppedCards(Func<ProjectCardViewModel, IEnumerable<WorkstreamCardViewModel>> members,
    Action<WorkstreamCardViewModel> stopNow)
{
    /// <summary>Lists each project's cards not yet stopped; none for a project that runs.</summary>
    public void Refresh(IReadOnlyList<ProjectCardViewModel> projects, TheseusSettings settings)
    {
        ArgumentNullException.ThrowIfNull(projects);
        ArgumentNullException.ThrowIfNull(settings);

        HeldCard hold = new HeldCard(settings);

        foreach (ProjectCardViewModel project in projects)
        {
            project.Unstopped = hold.HoldsProject(project.Name)
                ? [.. members(project).Select(card => (Card: card, Unstopped: new UnstoppedCard(card.Key, card.Title, card.Lifecycle, card.Run.StopStage)))
                    .Where(each => each.Unstopped.Why is not null)
                    .Select(each => new UnstoppedCardViewModel(each.Unstopped, () => stopNow(each.Card)))]
                : [];
        }
    }
}
