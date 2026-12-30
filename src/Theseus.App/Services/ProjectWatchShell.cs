using Theseus.App.ViewModels;
using Theseus.Model.Domain;
using Theseus.Model.Links;
using Theseus.Model.Projects;
using Theseus.Model.Settings;
using Theseus.Model.Worktrees;

namespace Theseus.App.Services;

/// <summary>What the looks over projects read of the board, and do through it.</summary>
public sealed record ProjectWatchShell
{
    /// <summary>The stores, for the cards' events.</summary>
    public required ShellStores Stores { get; init; }

    /// <summary>The board's cards.</summary>
    public required Func<IReadOnlyList<BoardSnapshotCard>> Cards { get; init; }

    /// <summary>Whether the board shows its archive, so which cards are running is not known.</summary>
    public required Func<bool> IsArchiveShown { get; init; }

    /// <summary>A project card's row and the machine's folders, or null for a card in no project.</summary>
    public required Func<BoardSnapshotCard, WorktreeRequest?> RequestOf { get; init; }

    /// <summary>The branch rules the owner granted, by project.</summary>
    public required Func<IReadOnlyDictionary<string, ProjectBranchGrant>> Grants { get; init; }

    /// <summary>The plan of every project that reads.</summary>
    public required Func<IEnumerable<ProjectFile>> Projects { get; init; }

    /// <summary>A project's lead card, or null.</summary>
    public required Func<ProjectFile, string?> LeadOfProject { get; init; }

    /// <summary>Whether the owner holds a card: paused, blocked, archived or stopped by them, or in a project that is.</summary>
    public required Func<string, bool> IsHeld { get; init; }

    /// <summary>Every link.</summary>
    public required Func<IReadOnlyList<Link>> Links { get; init; }

    /// <summary>Whether a card's session is running, starting or queued.</summary>
    public required Func<string, bool> IsRunning { get; init; }

    /// <summary>The lead card of a card's project, or null.</summary>
    public required Func<string, string?> LeadOf { get; init; }

    /// <summary>Tells the lead of a card's project something.</summary>
    public required Action<string, string> TellLead { get; init; }

    /// <summary>Does work away from the window's thread, showing what it is, then applies what it gives back.</summary>
    public required Func<string, Func<Action>, Task> OffThread { get; init; }

    /// <summary>Runs git.</summary>
    public required IGit Git { get; init; }

    /// <summary>The time now.</summary>
    public required Func<DateTimeOffset> Now { get; init; }
}
