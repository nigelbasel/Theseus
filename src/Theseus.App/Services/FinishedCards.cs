using Theseus.Model.Domain;
using Theseus.Model.Links;
using Theseus.Model.Settings;
using Theseus.Model.Worktrees;

namespace Theseus.App.Services;

/// <summary>The finished cards of a board read once, and what the cards still at work hold of them.</summary>
public sealed class FinishedCards
{
    private readonly ProjectWatchShell _shell;
    private readonly IReadOnlyDictionary<string, DateTimeOffset> _accepted;
    private readonly IReadOnlyDictionary<string, ProjectBranchGrant> _grants;
    private readonly Lazy<IReadOnlyList<BoardSnapshotCard>> _atWork;
    private readonly Lazy<IReadOnlySet<string>> _foldersInUse;
    private readonly Lazy<IReadOnlySet<(string? Project, string? Branch)>> _branchesInUse;

    /// <summary>Reads the board.</summary>
    public FinishedCards(ProjectWatchShell shell)
    {
        ArgumentNullException.ThrowIfNull(shell);

        _shell = shell;
        _grants = shell.Grants();
        _accepted = shell.Links().Where(link => link is { IsActive: true, Kind: LinkKind.ReportsBack })
            .GroupBy(link => link.From, StringComparer.OrdinalIgnoreCase).Where(owed => owed.All(link => link.SatisfiedUtc is not null))
            .ToDictionary(owed => owed.Key, owed => owed.Max(link => link.SatisfiedUtc!.Value), StringComparer.OrdinalIgnoreCase);
        _atWork = new(() => [.. shell.Cards().Where(IsAtWork)]);
        _foldersInUse = new(() => _atWork.Value.SelectMany(FoldersOf).ToHashSet(StringComparer.OrdinalIgnoreCase));
        _branchesInUse = new(() => _atWork.Value.Select(shell.RequestOf).OfType<WorktreeRequest>()
            .Select(request => (request.ProjectName, request.Branch?.Trim())).ToHashSet());
        All = [.. shell.Cards().Where(card => _accepted.ContainsKey(card.Key) && !IsRunning(card))];
    }

    /// <summary>Every card whose reports are accepted and that has no session.</summary>
    public IReadOnlyList<BoardSnapshotCard> All { get; }

    /// <summary>The folders of every card still at work.</summary>
    public IReadOnlySet<string> FoldersInUse => _foldersInUse.Value;

    /// <summary>When the last of a finished card's reports was accepted.</summary>
    public DateTimeOffset AcceptedUtc(BoardSnapshotCard card) => _accepted[card.Key];

    /// <summary>What may be cleared up after a finished card, or null when its project's rules do not allow it or a card at work shares its branch.</summary>
    public FinishedWork? WorkOf(BoardSnapshotCard card)
    {
        if (_shell.RequestOf(card) is not { ProjectName: { } project } request
            || !_grants.TryGetValue(project, out ProjectBranchGrant? grant) || grant.Kind != BranchGrantKind.MergeIntoPrimary
            || !string.Equals(grant.Primary, request.PrimaryBranch?.Trim(), StringComparison.Ordinal)
            || _branchesInUse.Value.Contains((project, request.Branch?.Trim())))
        {
            return null;
        }

        return new FinishedWork(card.Key, card.Title, AcceptedUtc(card), request, FoldersOf(card), FoldersInUse);
    }

    // A Review or Tests card works in its step's folder, which the step's own card holds for as long as it needs it.
    private bool IsAtWork(BoardSnapshotCard card) => IsRunning(card)
        || !(card.IsDone || card.Workstream.IsArchived || card.Workstream.ChecksFor is not null || _accepted.ContainsKey(card.Key));

    private bool IsRunning(BoardSnapshotCard card) => card.IsLive || _shell.IsRunning(card.Key);

    private static IReadOnlyList<string> FoldersOf(BoardSnapshotCard card) => [card.Workstream.WorkingDirectory, .. card.Workstream.AddDirectories];
}
