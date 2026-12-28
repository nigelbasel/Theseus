using Theseus.Model.Worktrees;

namespace Theseus.App.Services;

/// <summary>What came of clearing up after a finished card.</summary>
/// <param name="Work">The card.</param>
/// <param name="Merged">The branches found merged.</param>
/// <param name="Left">Why anything was left, a sentence each; empty when nothing was.</param>
public sealed record ClearedWork(FinishedWork Work, IReadOnlyList<MergedBranch> Merged, IReadOnlyList<string> Left);
