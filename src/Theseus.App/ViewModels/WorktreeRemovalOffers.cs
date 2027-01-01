using Theseus.Model.Projects;
using Theseus.Model.Worktrees;

namespace Theseus.App.ViewModels;

/// <summary>
/// Offers the clean worktrees of cards just archived for removal, as a checklist (worktree-per-repo AC 14 to 17). The archive
/// stands whatever is answered; a worktree with changes is named and kept; no branch is ever deleted. Git runs in the
/// background, and offers made close together are asked about one after another. Used on the window's thread.
/// </summary>
/// <param name="git">The git the worktrees are looked at and removed with.</param>
/// <param name="presses">Runs the git work.</param>
/// <param name="foldersInUse">The folders of every card the board holds that is not archived.</param>
/// <param name="isArchived">Whether a card is still archived, by its key.</param>
/// <param name="ask">Asks the user which to remove; null when they remove none.</param>
/// <param name="say">Told what came of it.</param>
public sealed class WorktreeRemovalOffers(Func<IGit> git, PressesOnce presses, Func<IReadOnlyList<string>> foldersInUse,
    Func<string, bool> isArchived, Func<Checklist, IReadOnlyList<string>?> ask, Action<string> say)
{
    private const string Press = "worktrees of archived cards";

    private Task _last = Task.CompletedTask;

    /// <summary>Offers them, once any earlier offer has been answered.</summary>
    public Task Offer(string worktreesFolder, IReadOnlyList<ArchivedWorktrees> archived) =>
        _last = OfferAfter(_last, worktreesFolder, archived, foldersInUse());

    private async Task OfferAfter(Task earlier, string worktreesFolder, IReadOnlyList<ArchivedWorktrees> archived, IReadOnlyList<string> usedAtPress)
    {
        // An earlier offer that failed holds up none after it.
        await Task.WhenAny(earlier);
        WorktreeClearUp clearUp = new(git());
        List<(string Key, WorktreeClearUpList Worktrees)> found = [];

        await presses.Run(Press, "Looking for worktrees to remove…", () =>
        {
            List<(string, WorktreeClearUpList)> looked = [.. archived.Select(card => (card.Key,
                clearUp.Find(worktreesFolder, card.Request.Slug, card.Request.Branch, folder => IsUsed(folder, usedAtPress))))];

            return () => found = looked;
        }, why => say($"The worktrees could not be looked at, so they are kept: {why}"));

        List<(string Key, RemovableWorktree Worktree)> offered = [.. found.SelectMany(each => each.Worktrees.Clean.Select(worktree => (each.Key, worktree)))
            .Where(each => MayGo(each.Key, each.worktree))];
        List<RemovableWorktree> clean = [.. offered.Select(each => each.Worktree)];
        List<RemovableWorktree> kept = [.. found.Where(each => isArchived(each.Key)).SelectMany(each => each.Worktrees.Kept)];

        if (clean.Count == 0)
        {
            if (kept.Count > 0)
            {
                say(Kept(kept));
            }

            return;
        }

        if (ask(Checklists.RemoveWorktrees(clean, kept)) is not { Count: > 0 } ticked)
        {
            say("No worktrees were removed.");

            return;
        }

        List<(string Key, RemovableWorktree Worktree)> chosen = [.. offered.Where(each => ticked.Contains(each.Worktree.Folder, StringComparer.OrdinalIgnoreCase))];
        List<string> refused = [];

        foreach ((string key, RemovableWorktree worktree) in chosen)
        {
            if (!MayGo(key, worktree))
            {
                refused.Add($"{worktree.Folder} was kept: a card works in it again.");

                continue;
            }

            await presses.Run(Press, $"Removing {Counted(chosen.Count)}…", () =>
            {
                string? whyNot = clearUp.Remove(worktree);

                return () => refused.AddRange(whyNot is null ? [] : [whyNot]);
            }, why => refused.Add($"{worktree.Folder} could not be removed: {why}"));
        }

        say(string.Join(" ", [$"Removed {Counted(chosen.Count - refused.Count)}; every branch is kept.", .. refused,
            .. kept.Count > 0 ? [Kept(kept)] : Array.Empty<string>()]));
    }

    // Asked again before each removal: the board can change while git looks, while the user answers, and between two removals.
    private bool MayGo(string key, RemovableWorktree worktree) => isArchived(key) && !IsUsed(worktree.Folder, foldersInUse());

    private static bool IsUsed(string folder, IReadOnlyList<string> used) => used.Any(new ListedWorktree(folder, null).Overlaps);

    private static string Counted(int worktrees) => $"{worktrees} {(worktrees == 1 ? "worktree" : "worktrees")}";

    private static string Kept(IReadOnlyList<RemovableWorktree> kept) => $"Kept {Checklists.Folders(kept)}: uncommitted changes or ignored files.";
}
