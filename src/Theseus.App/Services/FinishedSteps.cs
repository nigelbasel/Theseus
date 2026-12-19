using Theseus.Model.Domain;
using Theseus.Model.Links;
using Theseus.Model.Projects;
using Theseus.Model.Reporting;
using Theseus.Model.Worktrees;

namespace Theseus.App.Services;

/// <summary>Which coding steps' work is over: landed in the primary branch, or reported back as done and given no more work since.</summary>
public sealed class FinishedSteps
{
    private readonly IGit _git;
    private readonly Func<string, BoardSnapshotCard?> _cardOf;
    private readonly Func<IReadOnlyList<Link>> _links;
    private readonly Func<string, DateTimeOffset?> _lastHandedWork;

    /// <summary>Creates the look-up, which runs git, so it is used off the window's thread.</summary>
    /// <param name="git">Git.</param>
    /// <param name="cardOf">A card by its key, or null.</param>
    /// <param name="links">Every link.</param>
    /// <param name="lastHandedWork">When a running card was last handed more work, or null.</param>
    public FinishedSteps(IGit git, Func<string, BoardSnapshotCard?> cardOf, Func<IReadOnlyList<Link>> links, Func<string, DateTimeOffset?> lastHandedWork)
    {
        _git = git;
        _cardOf = cardOf;
        _links = links;
        _lastHandedWork = lastHandedWork;
    }

    /// <summary>Why the step's work is over, or null while it goes on.</summary>
    public FinishedStep? Of(CheckStepFacts step)
    {
        ArgumentNullException.ThrowIfNull(step);

        if (_cardOf(step.Builder) is not { } card)
        {
            return null;
        }

        DateTimeOffset? reported = ReportedAsDone(card);

        return HasLanded(step, card.Workstream)
                ? new FinishedStep($"its work has landed in {step.BaseBranch}", true) { ReportedUtc = reported, GoesOn = card.IsLive && reported is null }
            : reported is not null ? new FinishedStep("it has reported back", false) { ReportedUtc = reported }
            : null;
    }

    private bool HasLanded(CheckStepFacts step, Workstream card) =>
        step is { Branch: { Length: > 0 } branch, BaseBranch.Length: > 0 }
        && new MergedWork([card.WorkingDirectory, .. card.AddDirectories], branch, step.BaseBranch).LastCommitUtc(_git) is not null;

    // A session started since, or work handed to a running one, means it was given more to do after that report.
    private DateTimeOffset? ReportedAsDone(BoardSnapshotCard card) =>
        _links().Where(link => link.IsActive && link.Kind == LinkKind.ReportsBack
                               && string.Equals(link.From, card.Key, StringComparison.OrdinalIgnoreCase))
            .Where(link => link.LatestReport is not null).MaxBy(link => link.LatestReport!.AtUtc) is { ReportIsRejected: false, LatestReport: { } latest }
        && (latest.Verdict is null || ReportVerdicts.ConfirmsInOnePress(latest.Verdict))
        && !(card.LastRunStartedUtc > latest.AtUtc) && !(_lastHandedWork(card.Key) > latest.AtUtc)
            ? latest.AtUtc
            : null;
}
