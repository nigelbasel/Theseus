namespace Theseus.Model.Projects;

/// <summary>A coding step as its review and tests need it.</summary>
/// <param name="Builder">The building card's key.</param>
/// <param name="Title">The building card's title.</param>
/// <param name="Slug">The step's slug, by which scenarios name it.</param>
/// <param name="RecordsFolder">The step's folder in the project home.</param>
/// <param name="BaseBranch">The project's primary branch, which the step's branch was made from; empty when none is named.</param>
/// <param name="HoldoutFolder">The project's holdout folder, or empty when it has none that can be read.</param>
/// <param name="Now">The time now.</param>
/// <param name="Worktree">
/// The folder where the step's branch is checked out, its own worktree, where its Review card reads; empty when it has none,
/// and its building card's folder is used.
/// </param>
public sealed record CheckStepFacts(
    string Builder,
    string Title,
    string Slug,
    string RecordsFolder,
    string BaseBranch,
    string HoldoutFolder,
    DateTimeOffset Now,
    string Worktree = "")
{
    /// <summary>The copy of <see cref="Worktree"/> its Tests card builds and runs in, so the builder's own builds never find its files locked; empty when it has no worktree.</summary>
    public string Scratch { get; init; } = string.Empty;

    /// <summary>Why <see cref="Scratch"/> could not be made, so its tests cannot start, or null.</summary>
    public string? NoScratchBecause { get; init; }

    /// <summary>Why the project's holdout folder cannot be used yet, so its tests are not started: given none, they would skip the hidden scenarios. Null when it can, or there is none.</summary>
    public string? NoHoldoutBecause { get; init; }

    /// <summary>What the step's change did to the tests that were there before it; null when it was not looked at for this pass.</summary>
    public TestComparison? TestChanges { get; init; }

    /// <summary>What its earlier passes compared, since the branch's base moves on when its work lands.</summary>
    public EarlierComparisons Compared { get; init; } = EarlierComparisons.None;

    /// <summary>The spec the owner accepted, which the reviewer compares the change with.</summary>
    public SpecForReview Spec { get; init; } = SpecForReview.None;

    /// <summary>The project's name.</summary>
    public string Project { get; init; } = string.Empty;

    /// <summary>The step's own branch, as its row names it, or null.</summary>
    public string? Branch { get; init; }
}
