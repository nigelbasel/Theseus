using System.Globalization;
using Theseus.Model.Domain;

namespace Theseus.Model.Projects.UseCases;

/// <summary>
/// A pass of review and tests has finished: the building card is told to finish when it found nothing, or what to fix
/// when it did. Tests that fail on the step's base commit too are the project's, so its lead is told of them. After five
/// passes without converging the step is paused, and Waits for you names what it cannot get past.
/// </summary>
public sealed class StepCheckEnd
{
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

    /// <summary>Acts on the step's latest finished pass; the step's checks as they now stand.</summary>
    /// <param name="step">The step.</param>
    /// <param name="finished">Why the step's work is over, or null while it goes on.</param>
    public CheckHistory Run(CheckStepFacts step, FinishedStep? finished = null)
    {
        ArgumentNullException.ThrowIfNull(step);

        CheckHistory history = _records(step.RecordsFolder).Read();

        if (history.Passes.Count == 0 || history.IsUnderway)
        {
            return history;
        }

        CheckPass pass = history.Passes[^1];
        TellLeadOfProjectDefects(step, history, pass);

        if (history.ClosedBecause is not null)
        {
            return history;
        }

        if (pass.IsClean)
        {
            _cards.Tell(step.Builder,
                $"Review and tests passed on pass {pass.Pass}: {history.Summary}. Finish the step as your brief says: merge, then "
                + "write your report and call report_back. Theseus adds the checks to your report's summary.", start: true);

            return history;
        }

        string found = Found(pass);

        if (finished is not null && (history.HasGivenUp || finished is { HasLanded: true, GoesOn: false }))
        {
            _cards.Tell(step.Builder, $"{found} Nothing here is yours to fix, since {finished.Why}.", start: false);

            return Close(step, finished, history);
        }

        if (history.HasGivenUp)
        {
            string reason = $"Review and tests did not converge after {pass.Pass} passes: {history.Sticking}";
            _cards.Tell(step.Builder, $"{found} {reason}. The user has been asked; wait for them.", start: false);
            _cards.Pause(step.Builder, reason);

            return history;
        }

        _cards.Tell(step.Builder,
            $"{found} Fix each, commit, then call now_at(\"review\", ...) for pass {pass.Pass + 1}.", start: true);

        return history;
    }

    /// <summary>
    /// Closes the checks of a step whose work is over when nothing will settle them: no card yet to report its half of the pass
    /// runs, or no pass is under way and nobody is left to fix what the last one found.
    /// </summary>
    /// <param name="step">The step.</param>
    /// <param name="finished">Why its work is over.</param>
    /// <param name="isRunning">Whether the step's Review or Tests card is running, starting or queued, by its role.</param>
    /// <returns>Whether they were closed.</returns>
    public bool CloseIfIdle(CheckStepFacts step, FinishedStep finished, Func<WorkstreamRole, bool> isRunning)
    {
        ArgumentNullException.ThrowIfNull(step);
        ArgumentNullException.ThrowIfNull(finished);
        ArgumentNullException.ThrowIfNull(isRunning);

        CheckHistory history = _records(step.RecordsFolder).Read();

        if (!history.HasAny || history.IsConverged || history.ClosedBecause is not null || WillGoOn(history, finished, isRunning))
        {
            return false;
        }

        Close(step, finished, history);

        return true;
    }

    private static bool WillGoOn(CheckHistory history, FinishedStep finished, Func<WorkstreamRole, bool> isRunning)
    {
        if (history.Current is { } pass)
        {
            return (pass.Review is null && isRunning(WorkstreamRole.Reviewer)) || (pass.Tests is null && isRunning(WorkstreamRole.Tester));
        }

        bool fixesWhatWasFound = finished.GoesOn || (!finished.HasLanded && !(finished.ReportedUtc > history.Passes[^1].FinishedUtc));

        return !history.HasGivenUp && fixesWhatWasFound;
    }

    private CheckHistory Close(CheckStepFacts step, FinishedStep finished, CheckHistory history)
    {
        StepCheckRecords records = _records(step.RecordsFolder);
        records.Close(finished.Why);
        _cards.LiftPause(step.Builder);

        if (finished.HasLanded && Unsettled(history) is { } unsettled)
        {
            TellLead(step, $"A defect for the project: {step.Title} has landed with its review and tests not settled. {unsettled}");
        }

        return records.Read();
    }

    // What the pass under way has found so far, else what the last finished one did; null when neither found anything.
    private static string? Unsettled(CheckHistory history)
    {
        if (history.Current is { } current && (current.Review?.Findings.Count > 0 || current.Tests is { Passed: false }))
        {
            return Found(current.Pass, current.Review, current.Tests);
        }

        return history.Passes.Count > 0 && !history.Passes[^1].IsClean ? Found(history.Passes[^1]) : null;
    }

    private void TellLeadOfProjectDefects(CheckStepFacts step, CheckHistory history, CheckPass pass)
    {
        HashSet<string> told = [.. history.Passes.SkipLast(1).SelectMany(earlier => earlier.Tests.FailingOnBase).Select(failure => failure.Test)];
        List<BaseFailure> found = [.. pass.Tests.FailingOnBase.Where(failure => !told.Contains(failure.Test))];

        if (found.Count > 0)
        {
            TellLead(step, string.Join(Environment.NewLine,
            [
                $"A defect for the project, found by the tests of {step.Title}, pass {pass.Pass}. These fail on the primary too "
                + $"(commit {pass.Tests.BaseCommit}), so they do not count against the step:",
                .. found.Select(failure => $"- {failure.Test}: {failure.Error}"),
            ]));
        }
    }

    private void TellLead(CheckStepFacts step, string text)
    {
        if (!_cards.TellLead(step.Builder, text))
        {
            _cards.Tell(step.Builder, $"This project has no lead to tell, so tell the user: {text}", start: false);
        }
    }

    private static string Found(CheckPass pass) => Found(pass.Pass, pass.Review, pass.Tests);

    private static string Found(int pass, ReviewHalf? review, TestsHalf? tests)
    {
        List<string> lines = [$"Pass {pass} of review and tests found work to do."];

        lines.AddRange((review?.Findings ?? []).Select(finding => $"- {finding.Id} ({finding.Kind}): {finding.Text}"));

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
