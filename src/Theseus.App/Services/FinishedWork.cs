using Theseus.Model.Worktrees;

namespace Theseus.App.Services;

/// <summary>A finished card whose branch may be cleared up.</summary>
/// <param name="Card">Its key.</param>
/// <param name="Title">Its title.</param>
/// <param name="AcceptedUtc">When its report was accepted.</param>
/// <param name="Request">Its row, and the machine's folders.</param>
/// <param name="Folders">The folders it worked in.</param>
/// <param name="OthersFolders">The folders of every card still at work.</param>
public sealed record FinishedWork(string Card, string Title, DateTimeOffset AcceptedUtc, WorktreeRequest Request, IReadOnlyList<string> Folders,
    IReadOnlyList<string> OthersFolders)
{
    /// <summary>Whether a card still at work has its folder in this one, or this one in its.</summary>
    public bool IsUsedElsewhere(string folder) => OthersFolders.Any(new ListedWorktree(folder, null).Overlaps);
}
