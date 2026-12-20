using Theseus.Model.Budgets;

namespace Theseus.Model.Running;

/// <summary>
/// One ended headless run, as the run ledger keeps it: what it cost, measured from its own output and never estimated,
/// how it ended, and whether it made progress, which is what the budgets and the circuit breakers read.
/// </summary>
/// <param name="RunId">The run's identifier.</param>
/// <param name="Workstream">The card's key.</param>
/// <param name="Project">The card's project, or null.</param>
/// <param name="SessionId">The Claude Code session it ran under.</param>
/// <param name="Reason">What asked for it.</param>
/// <param name="StartedUtc">When it started.</param>
/// <param name="EndedUtc">When its process exited.</param>
/// <param name="Outcome">How it ended.</param>
/// <param name="CostUsd">Its cost from its last result, or null when it produced none.</param>
/// <param name="Tokens">Its tokens, summed over its results.</param>
public sealed record RunRecord(
    Guid RunId,
    string Workstream,
    string? Project,
    string SessionId,
    RunReason Reason,
    DateTimeOffset StartedUtc,
    DateTimeOffset EndedUtc,
    RunOutcome Outcome,
    decimal? CostUsd,
    RunTokens Tokens)
{
    /// <summary>How soon after its start Claude Code ending with an error means the start failed, not that a session's work ended.</summary>
    public static readonly TimeSpan StartLimit = TimeSpan.FromMinutes(2);

    /// <summary>The project's piece of work the card was on, when known, so cost can be told per piece.</summary>
    public string? Piece { get; init; }

    /// <summary>
    /// For a scenario writer, the built work it was started to write test cases for, by slug: Theseus's retries follow
    /// these runs, not its own lifetime. Null otherwise.
    /// </summary>
    public IReadOnlyList<string>? ForWork { get; init; }

    /// <summary>The limit it stopped at, when its outcome is <see cref="RunOutcome.StoppedAtLimit"/>.</summary>
    public BudgetLimit? Limit { get; init; }

    /// <summary>The card's sentence for the limit: measured against limit.</summary>
    public string? LimitDetail { get; init; }

    /// <summary>The first line of the error it ended with, for the same-error breaker.</summary>
    public string? Error { get; init; }

    /// <summary>Whether it made a commit or wrote a record through the Theseus tools while it ran.</summary>
    public bool MadeProgress { get; init; }

    /// <summary>
    /// Whether it was the one resume, after a hard cost stop, that only writes the handoff. Such a run is counted in
    /// the budgets but not by the breakers: it was told to do nothing else.
    /// </summary>
    public bool IsHandoffRun { get; init; }

    /// <summary>Its process's exit code.</summary>
    public int ExitCode { get; init; }

    /// <summary>Whether its session can be taken to have read what it was started with: it answered, finished, or ran on.</summary>
    public bool HasReadItsPrompt => Outcome == RunOutcome.Completed || Tokens.Counted > 0 || EndedUtc - StartedUtc > StartLimit;

    /// <summary>Why its start came to nothing, or null when it did not.</summary>
    public string? WhyNotStarted =>
        !IsHandoffRun && (Outcome == RunOutcome.FailedStart || (Outcome == RunOutcome.Crashed && EndedUtc - StartedUtc < StartLimit))
            ? $"its headless run failed as it began: {Error ?? $"Claude Code ended with error {ExitCode}"}"
            : null;
}
