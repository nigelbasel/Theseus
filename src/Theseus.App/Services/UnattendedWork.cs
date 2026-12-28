using Theseus.Model.Domain;
using Theseus.Model.Links;
using Theseus.Model.Projects;

namespace Theseus.App.Services;

/// <summary>
/// Tells a project's lead of a criterion under way that nobody works on and that does not say what it waits for: once, and
/// again only after a card has worked on its objective since.
/// </summary>
/// <param name="shell">What it reads of the board, and tells through it.</param>
public sealed class UnattendedWork(ProjectWatchShell shell)
{
    private HashSet<(string Project, string Criterion)> _before = [];

    /// <summary>Looks at every project that runs. On the window's thread; it reads only what the board holds.</summary>
    public void Look()
    {
        if (shell.IsArchiveShown())
        {
            return;
        }

        HashSet<(string Project, string Criterion)> now = [];

        foreach (ProjectFile file in shell.Projects())
        {
            if (shell.LeadOfProject(file) is not { } lead || shell.IsHeld(lead))
            {
                continue;
            }

            IReadOnlyList<UnattendedCriterion> found = new UnattendedCriteria(file, IsAtWork).All;
            now.UnionWith(found.Select(each => (file.Name, each.Text)));

            // Told only when it still holds at the next look, so a card between two sessions is not news.
            Tell(lead, [.. found.Where(each => _before.Contains((file.Name, each.Text)) && !IsTold(lead, each))]);
        }

        _before = now;
    }

    private void Tell(string lead, IReadOnlyList<UnattendedCriterion> news)
    {
        if (news.Count == 0)
        {
            return;
        }

        foreach (UnattendedCriterion each in news)
        {
            shell.Stores.CardEvents.Append(new CardEvent(shell.Now(), lead, Said(each)) { Kind = CardEventKind.ToldUnattended });
        }

        shell.TellLead(lead, string.Join(Environment.NewLine,
        [
            "Nobody works on these, and they do not say what they wait for. For each, start a card, say what it waits for with "
            + "set_waiting, or move it to a later objective:",
            .. news.Select(each => $"- {each.Objective}: {each.Text}"),
        ]));
    }

    private bool IsTold(string lead, UnattendedCriterion criterion) =>
        shell.Stores.CardEvents.For(lead).LastOrDefault(each => each.Kind == CardEventKind.ToldUnattended && each.Text == Said(criterion)) is { } told
        && !shell.Cards().Any(card => criterion.Cards.Contains(card.Key, StringComparer.OrdinalIgnoreCase) && card.LastRunStartedUtc > told.AtUtc);

    private bool IsAtWork(string card) => shell.IsRunning(card)
        || shell.Cards().Any(each => string.Equals(each.Workstream.ChecksFor, card, StringComparison.OrdinalIgnoreCase) && shell.IsRunning(each.Key))
        || shell.Links().Any(link => link is { IsActive: true, Kind: LinkKind.ReportsBack, LatestReport: not null, SatisfiedUtc: null, ReportIsRejected: false }
            && string.Equals(link.From, card, StringComparison.OrdinalIgnoreCase));

    private static string Said(UnattendedCriterion criterion) => $"Told that nobody works on: {criterion.Objective}: {criterion.Text}";
}
