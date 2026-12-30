using Theseus.Model.Repos;

namespace Theseus.Model.Worktrees;

/// <summary>
/// Clears up after a finished card whose work is merged: its worktrees, its branch in each clone, and its branch on the
/// server. Only a branch whose every commit the server's primary branch holds is touched, so nothing removed is lost, and
/// each deletion names the commit it was proved at, so a branch that has moved since is refused by git itself.
/// </summary>
/// <param name="git">Runs git.</param>
public sealed class MergedBranchClearUp(IGit git)
{
    // Without this a sign-in helper may open a window for a person who is not there.
    private static readonly string[] Unattended = ["-c", "credential.interactive=false"];

    /// <summary>What is left of the card's branch, found through its folders and through its row's repos. Changes nothing but the clone's record of the server's primary.</summary>
    /// <param name="request">The card's row and the machine's folders.</param>
    /// <param name="cardFolders">The folders the card works in.</param>
    /// <param name="isPrimary">Whether a branch is some project's primary.</param>
    /// <param name="isUsedElsewhere">Whether another card still works in a folder.</param>
    public MergedBranchList Find(WorktreeRequest request, IEnumerable<string> cardFolders, Func<string, bool> isPrimary, Func<string, bool> isUsedElsewhere)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(cardFolders);
        ArgumentNullException.ThrowIfNull(isPrimary);
        ArgumentNullException.ThrowIfNull(isUsedElsewhere);

        List<MergedBranch> merged = [];
        List<string> kept = [];
        bool isServerUnread = false;

        if (request.Branch?.Trim() is not { } branch || request.PrimaryBranch?.Trim() is not { } primary
            || !RowRepos.MakesWorktrees(branch) || !RowRepos.MakesWorktrees(primary)
            || string.Equals(branch, primary, StringComparison.OrdinalIgnoreCase) || isPrimary(branch))
        {
            return new MergedBranchList(merged, kept);
        }

        foreach (string clone in ClonesOf(request, cardFolders, branch, kept))
        {
            isServerUnread |= !Look(clone, branch, primary, isUsedElsewhere, merged, kept);
        }

        return new MergedBranchList(merged, kept) { IsServerUnread = isServerUnread };
    }

    /// <summary>
    /// Removes a branch on the server, then its worktrees, then the branch in its clone; null when all are gone, else why it
    /// stopped. The server goes first, so a refusal leaves the clone and its worktrees to find it by.
    /// </summary>
    public string? Remove(MergedBranch branch)
    {
        ArgumentNullException.ThrowIfNull(branch);

        string reference = $"refs/heads/{branch.Branch}";

        if (TipOf(branch.ClonePath, reference) != branch.LocalTip)
        {
            return $"{branch.Branch} in {branch.ClonePath} was kept: it has moved since it was checked.";
        }

        WorktreeClearUp worktrees = new WorktreeClearUp(git);

        if (branch.Worktrees.Select(worktrees.WhyKept).OfType<string>().FirstOrDefault() is { } kept)
        {
            return kept;
        }

        if (branch.ServerTip is { } server
            && git.Run(branch.ClonePath, [.. Unattended, "push", $"--force-with-lease={reference}:{server}", "origin", $":{reference}"]) is { Succeeded: false })
        {
            return $"{branch.Branch} on the server of {branch.Repo} was kept: the server refused to delete it, or it has moved.";
        }

        foreach (string folder in branch.Worktrees)
        {
            if (worktrees.Remove(new RemovableWorktree(folder, branch.Repo, branch.ClonePath, branch.Branch)) is { } why)
            {
                return why;
            }
        }

        return branch.LocalTip is { } local && git.Run(branch.ClonePath, "update-ref", "-d", reference, local) is { Succeeded: false } refused
            ? $"{branch.Branch} in {branch.ClonePath} was kept: {refused.FirstErrorLine}"
            : null;
    }

    // False when the server could not be read, so what it still holds is not known.
    private bool Look(string clone, string branch, string primary, Func<string, bool> isUsedElsewhere, List<MergedBranch> merged, List<string> kept)
    {
        string repo = Path.GetFileName(clone);
        string reference = $"refs/heads/{branch}";
        GitResult tip = AskTip(clone, reference);

        // git answers 1 for a branch that is not there; anything else is no answer.
        if (tip.ExitCode is not (0 or 1))
        {
            kept.Add($"{branch} in {repo}: it could not be read.");

            return true;
        }

        string? local = tip.Succeeded ? tip.Output.Trim() : null;
        GitResult listed = git.Run(clone, [.. Unattended, "ls-remote", "--symref", "origin", reference, $"refs/heads/{primary}", "HEAD"]);

        if (!listed.Succeeded)
        {
            if (local is not null)
            {
                kept.Add($"{branch} in {repo}: its server could not be read.");
            }

            return false;
        }

        string[] lines = listed.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        bool isTrunk = lines.Contains($"ref: {reference}\tHEAD", StringComparer.Ordinal);
        Dictionary<string, string> server = lines.Where(line => !line.StartsWith("ref: ", StringComparison.Ordinal))
            .Select(line => line.Split('\t')).Where(parts => parts.Length == 2).ToDictionary(parts => parts[1], parts => parts[0], StringComparer.Ordinal);
        string? pushed = server.GetValueOrDefault(reference);

        if (local is null && pushed is null)
        {
            return true;
        }

        GitResult checkedOut = git.Run(clone, "worktree", "list", "--porcelain");
        IReadOnlyList<ListedWorktree> worktrees = ListedWorktree.Parse(checkedOut.Output);
        List<string> folders = [.. worktrees.Where(each => each.Branch == branch).Select(each => each.Folder)];

        string? why = !checkedOut.Succeeded || worktrees.Count == 0 ? "its worktrees could not be listed"
            : isTrunk ? "it is the repo's default branch"
            : folders.Any(folder => worktrees[0].Is(folder)) ? "it is checked out in the clone itself"
            : folders.FirstOrDefault(isUsedElsewhere) is { } used ? $"another card works in {used}"
            : folders.Any(folder => !git.Run(folder, "rev-parse", "HEAD").Succeeded) ? "its worktree cannot be read"
            : !server.ContainsKey($"refs/heads/{primary}") ? $"the server has no {primary}"
            : !Fetch(clone, primary) ? $"{primary} could not be fetched from the server"
            : !IsHeldBy(clone, primary, [local, pushed]) ? $"{primary} on the server does not hold every commit of it. If it was squash-merged, delete it by hand"
            : null;

        if (why is null)
        {
            merged.Add(new MergedBranch(clone, branch, local, pushed, folders));
        }
        else
        {
            kept.Add($"{branch} in {repo}: {why}.");
        }

        return true;
    }

    private bool Fetch(string clone, string primary) =>
        git.Run(clone, [.. Unattended, "fetch", "--no-tags", "origin", $"+refs/heads/{primary}:refs/remotes/origin/{primary}"]).Succeeded;

    private bool IsHeldBy(string clone, string primary, IEnumerable<string?> tips) =>
        tips.OfType<string>().All(tip => git.Run(clone, "merge-base", "--is-ancestor", tip, $"refs/remotes/origin/{primary}").Succeeded);

    private string? TipOf(string clone, string reference) => AskTip(clone, reference) is { Succeeded: true } tip ? tip.Output.Trim() : null;

    private GitResult AskTip(string clone, string reference) => git.Run(clone, "rev-parse", "--verify", "--quiet", reference);

    private IEnumerable<string> ClonesOf(WorktreeRequest request, IEnumerable<string> cardFolders, string branch, List<string> kept)
    {
        List<string> fromFolders = [];

        foreach (string folder in cardFolders.Where(folder => folder.Length > 0 && GitBranchReader.Read(folder) == branch))
        {
            if (CloneOf(folder) is { } clone)
            {
                fromFolders.Add(clone);
            }
            else
            {
                kept.Add($"{branch} in {folder}: its worktrees could not be listed.");
            }
        }

        IEnumerable<string> fromRow = [];

        if (!string.IsNullOrWhiteSpace(request.ClonesFolder))
        {
            CloneLocator clones = new CloneLocator(request.ClonesFolder);
            fromRow = RowRepos.For(request.ReposCell, request.ProjectText, request.ProjectName).Where(repo => !repo.IsWorkedInPlace)
                .Select(repo => clones.Find(repo.Reference).ClonePath).OfType<string>();
        }

        return fromFolders.Concat(fromRow).Distinct(StringComparer.OrdinalIgnoreCase);
    }

    private string? CloneOf(string folder) =>
        git.Run(folder, "worktree", "list", "--porcelain") is { Succeeded: true } listed ? ListedWorktree.Parse(listed.Output).FirstOrDefault()?.Folder : null;
}
