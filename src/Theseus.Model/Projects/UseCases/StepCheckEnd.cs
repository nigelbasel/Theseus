using System.Globalization;
using Theseus.Model.Domain;

namespace Theseus.Model.Projects.UseCases;

/// <summary>
/// A pass of review and tests has finished: the building card is told to finish when it found nothing, or what to fix
/// when it did. Tests that fail on the step's base commit too are the project's, so its lead is told of them. After five
/// passes without converging the step is paused and its project's lead decides what happens; the owner is asked only when
/// the lead asks him, or when the project has no lead.
/// </summary>
public sealed class StepCheckEnd
{
    // How long a builder that was told what to fix is given to start, before it counts as not at work.
    private static readonly TimeSpan TimeToStart = TimeSpan.FromMinutes(5);

    private static readonly string NotRechecked = $"{Environment.NewLine}This was not checked again on the primary as it now stands, so see that each still "
        + "holds there before acting on it.";

    private readonly ICheckCards _cards;
    private readonly Func<string, StepCheckRecords> _records;

    /// <summary>Creates the use case.</summary>
    /// <param name="cards">The board.</param>
    /// <param name="records">A step's check records, by its folder.</param>
    public StepCheckEnd(ICheckCards cards, Func<string, StepCheckRecords> records)
    {
        _cards = cards;
        _records = records;
    }

    /// <summary>
    /// Acts on the step's latest finished pass, once; the step's checks as they now stand. When telling anyone of it fails, it
    /// stays untold and is acted on again when next asked.
    /// </summary>
    /// <param name="step">The step.</param>
    /// <param name="finished">Why the step's work is over, or null while it goes on.</param>
    public CheckHistory Run(CheckStepFacts step, FinishedStep? finished = null)
    {
        ArgumentNullException.ThrowIfNull(step);

        StepCheckRecords records = _records(step.RecordsFolder);
        CheckHistory history = records.Read();

        if (!history.IsUntold)
        {
            return history;
        }

        Act(step, finished, records, history);
        records.Told();

        return records.Read();
    }

    private void Act(CheckStepFacts step, FinishedStep? finished, StepCheckRecords records, CheckHistory history)
    {
        CheckPass pass = history.Passes[^1];
        TellLeadOfProjectDefects(step, history.Passes.SkipLast(1), pass.Pass, pass.Tests);

        if (pass.IsClean)
        {
            _cards.Tell(step.Builder,
                $"Review and tests passed on pass {pass.Pass}: {history.Summary}. Finish the step as your brief says: merge, then "
                + "write your report and call report_back. Theseus adds the checks to your report's summary.", start: finished is not { HasLanded: true, ReportedUtc: not null });

            return;
        }

        string found = Found(pass);

        if (finished is { GoesOn: true } && history.HasGivenUp)
        {
            records.LetRunOn();
            history = records.Read();
        }

        if (finished is not null && (history.HasGivenUp || finished is { HasLanded: true, GoesOn: false }))
        {
            _cards.Tell(step.Builder, $"{found} Nothing here is yours to fix, since {finished.Why}.", start: false);
            Close(step, finished, records, history);

            return;
        }

        if (history.HasGivenUp)
        {
            string reason = $"Review and tests did not settle after {pass.Pass} passes: {history.Sticking}";
            bool withLead = IsAtWork(_cards.LeadOf(step.Builder), step.Builder) && _cards.TellLead(step.Builder, ForLead(step, pass.Pass, found));

            if (withLead)
            {
                records.HandToLead();
            }

            string decides = withLead ? "the project's lead decides what happens" : "the owner is asked what to do";
            _cards.Tell(step.Builder, $"{found} {reason}. You are paused, and {decides}. When you next run, do what you are told; if nothing is "
                + $"said, fix each, commit, then call now_at(\"review\", ...) for pass {pass.Pass + 1}.", start: false);
            _cards.Pause(step.Builder, reason);

            return;
        }

        _cards.Tell(step.Builder,
            $"{found} Fix each, commit, then call now_at(\"review\", ...) for pass {pass.Pass + 1}.", start: true);
    }

    /// <summary>
    /// Closes the checks of a step whose work is over when nothing will settle them: no card yet to report its half of the pass
    /// runs, or no pass is under way and its builder is not at work on what the last one found.
    /// </summary>
    /// <param name="step">The step.</param>
    /// <param name="finished">Why its work is over.</param>
    /// <param name="isRunning">Whether the step's Review or Tests card, or for no role its building card, is running, starting or queued.</param>
    /// <param name="cannotBeTold">Whether telling its last pass's result has been given up, so the pass is closed like any other.</param>
    /// <returns>Whether they were closed.</returns>
    public bool CloseIfIdle(CheckStepFacts step, FinishedStep finished, Func<WorkstreamRole, bool> isRunning, bool cannotBeTold = false)
    {
        ArgumentNullException.ThrowIfNull(step);
        ArgumentNullException.ThrowIfNull(finished);
        ArgumentNullException.ThrowIfNull(isRunning);

        StepCheckRecords records = _records(step.RecordsFolder);
        CheckHistory history = records.Read();

        if (!history.HasAny || history.IsConverged || (history.IsUntold && !cannotBeTold) || history.ClosedBecause is not null
            || WillGoOn(step, history, finished, isRunning))
        {
            return false;
        }

        Close(step, finished, records, history);

        return true;
    }

    private static bool WillGoOn(CheckStepFacts step, CheckHistory history, FinishedStep finished, Func<WorkstreamRole, bool> isRunning)
    {
        if (history.Current is { } pass)
        {
            return (pass.Review is null && isRunning(WorkstreamRole.Reviewer)) || (pass.Tests is null && isRunning(WorkstreamRole.Tester));
        }

        if (finished.GoesOn)
        {
            return true;
        }

        DateTimeOffset found = history.Passes[^1].FinishedUtc;
        bool wasSentBack = !finished.HasLanded && !history.HasGivenUp && !(finished.ReportedUtc > found);

        return wasSentBack && (isRunning(WorkstreamRole.None) || step.Now - found < TimeToStart);
    }

    private void Close(CheckStepFacts step, FinishedStep finished, StepCheckRecords records, CheckHistory history)
    {
        _cards.LiftPause(step.Builder);

        if (history.Current is { Tests: { } tests } current)
        {
            TellLeadOfProjectDefects(step, history.Passes, current.Pass, tests);
        }

        string? unsettled = Unsettled(history);
        bool isRechecked = history.Current is { } last && (last.Review?.Findings.Count > 0 || last.Tests is { Passed: false })
            ? IsRechecked(last.Review, last.Tests)
            : history.Passes.Count == 0 || IsRechecked(history.Passes[^1].Review, history.Passes[^1].Tests);

        if (finished.GoesOn)
        {
            string closed = "The pass under way was closed, since its cards stopped before both had reported. Fix anything found, commit, then "
                + "call now_at(\"review\", ...) for another.";
            _cards.Tell(step.Builder, unsettled is null ? closed : $"{unsettled}{Environment.NewLine}{closed}", start: false);
        }
        else if (finished.HasLanded && unsettled is not null)
        {
            TellLead(step, $"A defect for the project: {step.Title} has landed with its review and tests not settled. {unsettled}{(isRechecked ? string.Empty : NotRechecked)}");
        }

        records.Close(finished.Why);
    }

    private static bool IsRechecked(ReviewHalf? review, TestsHalf? tests) =>
        (review is not { Findings.Count: > 0 } || review.IsRechecked) && (tests is not { Passed: false } || tests.IsRechecked);

    // What the pass under way has found so far, else what the last finished one did; null when neither found anything.
    private static string? Unsettled(CheckHistory history)
    {
        if (history.Current is { } current && (current.Review?.Findings.Count > 0 || current.Tests is { Passed: false }))
        {
            return Found(current.Pass, current.Review, current.Tests);
        }

        return history.Passes.Count > 0 && !history.Passes[^1].IsClean ? Found(history.Passes[^1]) : null;
    }

    private void TellLeadOfProjectDefects(CheckStepFacts step, IEnumerable<CheckPass> before, int pass, TestsHalf tests)
    {
        HashSet<string> told = [.. before.SelectMany(earlier => earlier.Tests.FailingOnBase).Select(failure => failure.Test)];
        List<BaseFailure> found = [.. tests.FailingOnBase.Where(failure => !told.Contains(failure.Test))];

        if (found.Count > 0)
        {
            TellLead(step, string.Join(Environment.NewLine,
            [
                $"A defect for the project, found by the tests of {step.Title}, pass {pass}. These fail on the primary too "
                + $"(commit {tests.BaseCommit}), so they do not count against the step:",
                .. found.Select(failure => $"- {failure.Test}: {failure.Error}"),
            ]) + (tests.PrimaryCommit.Length > 0 ? $"{Environment.NewLine}They still fail there as it now stands (commit {tests.PrimaryCommit})." : NotRechecked));
        }
    }

    private void TellLead(CheckStepFacts step, string text)
    {
        if (!_cards.TellLead(step.Builder, text))
        {
            _cards.Tell(step.Builder, $"This project has no lead to tell, so tell the user: {text}", start: false);
        }
    }

    // A lead that is not running would not see what it is told until something started it, and a card never settles its own checks.
    private bool IsAtWork(string? lead, string builder) =>
        lead is not null && !string.Equals(lead, builder, StringComparison.OrdinalIgnoreCase) && _cards.IsRunning(lead);

    private static string ForLead(CheckStepFacts step, int passes, string found) => string.Join(Environment.NewLine,
    [
        $"Review and tests of {step.Title} did not settle after {passes} passes, so it is paused, and it is yours to decide what happens.",
        found,
        $"Fix it yourself in its worktree and commit, then call settle_checks(card: \"{step.Builder}\", choice: \"run_again\"); or send it back "
        + "with choice \"send_back\" and a note saying what to do. Only when it needs the owner's decision, use choice \"ask_owner\" and say "
        + "why in a sentence he can read with no context.",
    ]);

    private static string Found(CheckPass pass) => Found(pass.Pass, pass.Review, pass.Tests);

    private static string Found(int pass, ReviewHalf? review, TestsHalf? tests)
    {
        List<string> lines = [$"Pass {pass} of review and tests found work to do."];

        lines.AddRange((review?.Findings ?? []).Select(finding => $"- {finding.Id} ({finding.Kind}): {finding.Text}"));

        if (review?.Findings.Any(finding => finding.Kind == FindingKind.TestWeakened) == true)
        {
            lines.Add("Put each weakened test back as it was. Only when the test expected the wrong thing, say in implementation.md what it asserted and why that "
                + "was wrong, for the reviewer to accept. When you moved it unchanged, say in implementation.md which file and test it is now. "
                + "When the spec and the test disagree, change neither, and ask.");
        }

        if (tests is { Failed: > 0 })
        {
            lines.Add($"- {tests.Failed.ToString(CultureInfo.InvariantCulture)} of {tests.Run.ToString(CultureInfo.InvariantCulture)} tests failed: {tests.Failures}");
        }

        lines.AddRange((tests?.FailingOnBase ?? []).Select(failure => $"- not counted: {failure.Line}"));
        lines.AddRange((tests?.Scenarios ?? []).Where(scenario => !scenario.Passed)
            .Select(scenario => $"- hidden scenario {scenario.Name} failed: {scenario.Reason}"));

        return string.Join(Environment.NewLine, lines);
    }
}
