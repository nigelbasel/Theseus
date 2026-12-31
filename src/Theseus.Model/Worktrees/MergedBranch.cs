namespace Theseus.Model.Worktrees;

/// <summary>A finished card's branch in one repo, whose every commit the server's primary branch was found to hold.</summary>
/// <param name="ClonePath">The clone it is in.</param>
/// <param name="Branch">Its name.</param>
/// <param name="LocalTip">The commit it was at in the clone, or null when the clone has no such branch.</param>
/// <param name="ServerTip">The commit it was at on the server, or null when the server has none.</param>
/// <param name="Worktrees">The worktrees it is checked out in.</param>
public sealed record MergedBranch(string ClonePath, string Branch, string? LocalTip, string? ServerTip, IReadOnlyList<string> Worktrees)
{
    /// <summary>The repo's name, for a notice.</summary>
    public string Repo => Path.GetFileName(ClonePath);
}
