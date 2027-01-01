using Theseus.Model.Domain;
using Theseus.Model.Duties;
using Theseus.Model.Projects;
using Theseus.Model.Settings;

namespace Theseus.App.ViewModels;

/// <summary>The board's cards as the duties and the overnight queue see them.</summary>
/// <param name="settings">The settings that say which cards and projects are held.</param>
/// <param name="waits">What waits for the cards' sessions.</param>
/// <param name="titleOf">A card's title from its key.</param>
/// <param name="projectTitle">A project's title from its name.</param>
public sealed class BoardDutyCards(TheseusSettings settings, DutyWaits waits, Func<string, string> titleOf, Func<string, string> projectTitle)
{
    /// <summary>One card.</summary>
    public DutyCard Of(WorkstreamCardViewModel card)
    {
        ArgumentNullException.ThrowIfNull(card);

        Workstream workstream = card.Workstream;
        string openSession = card.IsLive ? workstream.LastSessionId ?? string.Empty : string.Empty;

        return new DutyCard(card.Key, card.Title, card.Lifecycle, card.IsLive || card.Lifecycle == SessionLifecycle.Ghost)
        {
            PausedByOwner = workstream is { IsPaused: true, PausedBy: null },
            PausedByCard = workstream is { IsPaused: true, PausedBy: { } by } ? titleOf(by) : null,
            IsBlocked = workstream.IsBlocked,
            IsArchived = workstream.IsArchived,
            StoppedByOwner = settings.CardsStoppedByOwner.Contains(card.Key, StringComparer.OrdinalIgnoreCase),
            StoppedProject = workstream.Project is { } project && new HeldCard(settings).HoldsProject(project) ? projectTitle(project) : null,
            IsAsking = card.Question is not null,
            IsStopping = waits.IsStopping(openSession) || card.StopPending,
            StatusSinceUtc = card.LifecycleSinceUtc,
            TellWaiting = waits.IsTold(openSession),
        };
    }
}
