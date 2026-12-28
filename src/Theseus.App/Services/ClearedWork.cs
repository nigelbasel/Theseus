using Theseus.Model.Worktrees;

namespace Theseus.App.Services;

/// <summary>What came of clearing up after a finished card.</summary>
/// <param name="Work">The card.</param>
/// <param name="Merged">The branches found merged.</param>
/// <param name="Kept">Why each branch not found merged was kept, a sentence each.</param>
/// <param name="Failed">Why each merged branch that would not go was left, a sentence each.</param>
public sealed record ClearedWork(FinishedWork Work, IReadOnlyList<MergedBranch> Merged, IReadOnlyList<string> Kept, IReadOnlyList<string> Failed)
{
    /// <summary>Why anything was left; empty when nothing was.</summary>
    public IReadOnlyList<string> Left => [.. Kept, .. Failed];
}
