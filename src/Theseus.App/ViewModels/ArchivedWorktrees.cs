using Theseus.Model.Worktrees;

namespace Theseus.App.ViewModels;

/// <summary>A card just archived, and what its worktrees were made for.</summary>
/// <param name="Key">The card.</param>
/// <param name="Request">Its slug, branch and repos.</param>
public sealed record ArchivedWorktrees(string Key, WorktreeRequest Request);
