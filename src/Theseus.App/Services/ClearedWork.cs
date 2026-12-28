using Theseus.Model.Worktrees;

namespace Theseus.App.Services;

/// <summary>What came of clearing up after a finished card.</summary>
/// <param name="Work">The card.</param>
/// <param name="Found">What git found of its branch.</param>
/// <param name="Tried">Each branch found merged, with why it would not go, or null when it went.</param>
public sealed record ClearedWork(FinishedWork Work, MergedBranchList Found, IReadOnlyList<(MergedBranch Branch, string? Why)> Tried)
{
    /// <summary>The repos its branch went from.</summary>
    public IReadOnlyList<string> Removed => [.. Tried.Where(each => each.Why is null).Select(each => each.Branch.Repo)];

    /// <summary>Why each merged branch that would not go was left, a sentence each.</summary>
    public IReadOnlyList<string> Failed => [.. Tried.Select(each => each.Why).OfType<string>()];

    /// <summary>Why anything was left; empty when nothing was.</summary>
    public IReadOnlyList<string> Left => [.. Found.Kept, .. Failed];
}
