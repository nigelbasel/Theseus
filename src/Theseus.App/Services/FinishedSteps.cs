using Theseus.Model.Domain;
using Theseus.Model.Links;
using Theseus.Model.Projects;
using Theseus.Model.Reporting;
using Theseus.Model.Worktrees;

namespace Theseus.App.Services;

/// <summary>Which coding steps' work is over: landed in the primary branch, or reported back and given no more work since.</summary>
public sealed class FinishedSteps
{
    private readonly IGit _git;
    private readonly Func<string, Workstream?> _cardOf;
    private readonly Func<IReadOnlyList<Link>> _links;
    private readonly Func<string, DateTimeOffset?> _lastGivenWork;

    /// <summary>Creates the look-up, which runs git, so it is used off the window's thread.</summary>
    /// <param name="git">Git.</param>
    /// <param name="cardOf">A card by its key, or null.</param>
    /// <param name="links">Every link.</param>
    /// <param name="lastGivenWork">When a card was last given more work, or null.</param>
    public FinishedSteps(IGit git, Func<string, Workstream?> cardOf, Func<IReadOnlyList<Link>> links, Func<string, DateTimeOffset?> lastGivenWork)
    {
        _git = git;
        _cardOf = cardOf;
        _links = links;
        _lastGivenWork = lastGivenWork;
    }

    /// <summary>Why the step's work is over, or null while it goes on.</summary>
    public FinishedStep? Of(CheckStepFacts step)
    {
        ArgumentNullException.ThrowIfNull(step);

        return HasLanded(step) ? new FinishedStep($"its work has landed in {step.BaseBranch}", true)
            : HasReportedBack(step.Builder) ? new FinishedStep("it has reported back", false)
            : null;
    }

    private bool HasLanded(CheckStepFacts step) =>
        step is { Branch: { Length: > 0 } branch, BaseBranch.Length: > 0 } && _cardOf(step.Builder) is { } card
        && new MergedWork([card.WorkingDirectory, .. card.AddDirectories], branch, step.BaseBranch).LastCommitUtc(_git) is not null;

    private bool HasReportedBack(string builder) =>
        _links().Where(link => link.IsActive && link.Kind == LinkKind.ReportsBack && !link.ReportIsRejected
                               && string.Equals(link.From, builder, StringComparison.OrdinalIgnoreCase))
            .Select(link => link.LatestReport).OfType<LinkReport>().MaxBy(report => report.AtUtc) is { } latest
        && (latest.Verdict is null || ReportVerdicts.ConfirmsInOnePress(latest.Verdict))
        && !(_lastGivenWork(builder) > latest.AtUtc);
}
