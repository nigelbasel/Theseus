using Theseus.App.ViewModels;
using Theseus.Model.Domain;
using Theseus.Model.Links;
using Theseus.Model.Settings;
using Theseus.Model.Worktrees;

namespace Theseus.App.Services;

/// <summary>
/// Clears up after each finished card of a project the owner granted branch rules: once its report is accepted, it has no
/// session and the server's primary holds its work, its worktrees and its branch go. What must stay is left, and the
/// project's lead is told why, once.
/// </summary>
/// <param name="shell">What it reads of the board, and does through it.</param>
public sealed class MergedWorkClearUp(ProjectWatchShell shell)
{
    /// <summary>How long a card is left after a look before it is looked at again.</summary>
    public static readonly TimeSpan Between = TimeSpan.FromHours(1);

    private readonly Dictionary<string, DateTimeOffset> _looked = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _leftLast = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<(string Card, DateTimeOffset AcceptedUtc)> _cleared = [];
    private bool _isLooking;

    /// <summary>Looks at every finished card that is due. On the window's thread; git runs away from it.</summary>
    public async Task Look()
    {
        DateTimeOffset now = shell.Now();
        List<FinishedWork> due = _isLooking || shell.IsArchiveShown() ? [] : [.. shell.Cards().Select(FinishedOf).OfType<FinishedWork>()
            .Where(work => !(now - _looked.GetValueOrDefault(work.Card, DateTimeOffset.MinValue) < Between))];

        if (due.Count == 0)
        {
            return;
        }

        _isLooking = true;

        try
        {
            due.ForEach(work => _looked[work.Card] = now);
            MergedBranchClearUp clearUp = new MergedBranchClearUp(shell.Git);
            List<string> primaries = [.. shell.Projects().Select(file => file.PrimaryBranch?.Trim()).OfType<string>()];
            List<(FinishedWork Work, MergedBranchList Found)> looked = [];
            await shell.OffThread("Looking for merged work to clear up…", () =>
            {
                List<(FinishedWork, MergedBranchList)> found = [.. due.Select(work => (work, clearUp.Find(work.Request, work.Folders,
                    branch => primaries.Contains(branch, StringComparer.OrdinalIgnoreCase), work.IsUsedElsewhere)))];

                return () => looked = found;
            });

            // Checked again: a card may have been started, or its folder taken up by another, while git was asked.
            List<(FinishedWork Work, MergedBranchList Found)> still = [.. looked.Where(each => IsStillFinished(each.Work))];

            if (still.Count == 0)
            {
                return;
            }

            await shell.OffThread("Clearing up merged work…", () =>
            {
                List<ClearedWork> done = [.. still.Select(each => new ClearedWork(each.Work, each.Found.Merged,
                    [.. each.Found.Kept, .. each.Found.Merged.Select(clearUp.Remove).OfType<string>()]))];

                return () => Say(done);
            });
        }
        finally
        {
            _isLooking = false;
        }
    }

    private void Say(IReadOnlyList<ClearedWork> done)
    {
        List<(string Lead, string Card, string Text)> news = [];

        foreach (ClearedWork each in done)
        {
            string card = each.Work.Card;

            if (each.Left.Count == 0)
            {
                _cleared.Add((card, each.Work.AcceptedUtc));
                _leftLast.Remove(card);

                if (each.Merged.Count > 0)
                {
                    Record(card, CardEventKind.ClearedUp, $"Cleared up: its work is merged, so {each.Work.Request.Branch} and its worktree are gone from "
                        + $"{string.Join(", ", each.Merged.Select(branch => branch.Repo))} and the server");
                }

                continue;
            }

            string left = string.Join(" ", each.Left);
            bool saidBefore = _leftLast.TryGetValue(card, out string? last) && last == left;
            _leftLast[card] = left;

            // Told only when it still holds at the next look, so work on its way to the primary, or a server out of reach for
            // a while, is not news.
            if (!saidBefore || shell.Stores.CardEvents.For(card).LastOrDefault(entry => entry.Kind == CardEventKind.LeftUncleared)?.Text == Left(left))
            {
                continue;
            }

            Record(card, CardEventKind.LeftUncleared, Left(left));

            if (shell.LeadOf(card) is { } lead && !string.Equals(lead, card, StringComparison.OrdinalIgnoreCase))
            {
                news.Add((lead, card, $"- {each.Work.Title}: {left}"));
            }
        }

        foreach (IGrouping<string, (string Lead, string Card, string Text)> lead in news.GroupBy(each => each.Lead, StringComparer.OrdinalIgnoreCase))
        {
            shell.TellLead(lead.First().Card, string.Join(Environment.NewLine,
                ["Theseus clears up a finished workstream's worktree and branch once the primary on the server holds its work. It left these, so they are yours to settle:",
                    .. lead.Select(each => each.Text)]));
        }
    }

    private static string Left(string why) => $"Its branch was not cleared up: {why}";

    private FinishedWork? FinishedOf(BoardSnapshotCard card)
    {
        if (AcceptedUtc(card.Key) is not { } accepted || _cleared.Contains((card.Key, accepted)) || !IsAtRest(card)
            || shell.RequestOf(card.Key) is not { ProjectName: { } project } request
            || !shell.Grants().TryGetValue(project, out ProjectBranchGrant? grant) || grant.Kind != BranchGrantKind.MergeIntoPrimary
            || !string.Equals(grant.Primary, request.PrimaryBranch?.Trim(), StringComparison.Ordinal))
        {
            return null;
        }

        List<BoardSnapshotCard> others = [.. shell.Cards().Where(other => other.Key != card.Key && !IsAtRest(other))];

        if (others.Any(other => shell.RequestOf(other.Key) is { } theirs && theirs.Branch?.Trim() == request.Branch?.Trim() && theirs.ProjectName == project))
        {
            return null;
        }

        return new FinishedWork(card.Key, card.Title, accepted, request, FoldersOf(card), [.. others.SelectMany(FoldersOf)]);
    }

    private bool IsStillFinished(FinishedWork work) => !shell.IsArchiveShown()
        && shell.Cards().FirstOrDefault(card => card.Key == work.Card) is { } card && FinishedOf(card) is { } now
        && now.AcceptedUtc == work.AcceptedUtc && now.OthersFolders.All(work.OthersFolders.Contains);

    // Neither running nor owed anything more: its session has ended and what it owed is accepted, or its card is done.
    private bool IsAtRest(BoardSnapshotCard card) => !card.IsLive && !shell.IsRunning(card.Key) && (card.IsDone || AcceptedUtc(card.Key) is not null);

    private DateTimeOffset? AcceptedUtc(string card)
    {
        List<Link> owed = [.. shell.Links().Where(link => link is { IsActive: true, Kind: LinkKind.ReportsBack }
            && string.Equals(link.From, card, StringComparison.OrdinalIgnoreCase))];

        return owed.Count > 0 && owed.All(link => link.SatisfiedUtc is not null) ? owed.Max(link => link.SatisfiedUtc) : null;
    }

    private void Record(string card, CardEventKind kind, string said) => shell.Stores.CardEvents.Append(new CardEvent(shell.Now(), card, said) { Kind = kind });

    private static IReadOnlyList<string> FoldersOf(BoardSnapshotCard card) => [card.Workstream.WorkingDirectory, .. card.Workstream.AddDirectories];
}
