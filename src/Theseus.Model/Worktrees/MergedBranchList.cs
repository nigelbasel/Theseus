namespace Theseus.Model.Worktrees;

/// <summary>What is left of a finished card's branch in its repos.</summary>
/// <param name="Merged">Where it can be proved merged, so it may go.</param>
/// <param name="Kept">Why it is left, a sentence for each other repo that still has it.</param>
public sealed record MergedBranchList(IReadOnlyList<MergedBranch> Merged, IReadOnlyList<string> Kept)
{
    /// <summary>Whether some repo's server could not be read, so more may be left than is said here.</summary>
    public bool IsServerUnread { get; init; }

    /// <summary>Whether nothing is left of it anywhere.</summary>
    public bool IsEmpty => Merged.Count == 0 && Kept.Count == 0;
}
