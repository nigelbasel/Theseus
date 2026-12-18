using System.Globalization;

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

        if (pass.IsClean)
        {
            _cards.Tell(step.Builder,
                $"Review and tests passed on pass {pass.Pass}: {history.Summary}. Finish the step as your brief says: merge, then "
                + "write your report and call report_back. Theseus adds the checks to your report's summary.", start: true);

            return history;
        }

        string found = Found(pass);

        TellLeadOfWhatLanded(step, finished, pass);

        if (finished is not null && (finished.HasLanded || history.HasGivenUp || history.ClosedBecause is not null))
        {
            _cards.Tell(step.Builder, $"{found} Nothing here is yours to fix, since {finished.Why}.", start: false);

            return Close(step, finished);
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

    /// <summary>Closes the checks of a step whose work is over when nothing will finish them: they gave up, or no card of the pass runs.</summary>
    /// <returns>Whether they were closed.</returns>
    public bool CloseIfIdle(CheckStepFacts step, FinishedStep finished, bool isBeingChecked)
    {
        ArgumentNullException.ThrowIfNull(step);
        ArgumentNullException.ThrowIfNull(finished);

        CheckHistory history = _records(step.RecordsFolder).Read();

        if (!history.HasGivenUp && (!history.IsUnderway || isBeingChecked))
        {
            return false;
        }

        if (history.HasGivenUp)
        {
            TellLeadOfWhatLanded(step, finished, history.Passes[^1]);
        }

        Close(step, finished);

        return true;
    }

    private CheckHistory Close(CheckStepFacts step, FinishedStep finished)
    {
        StepCheckRecords records = _records(step.RecordsFolder);
        records.Close(finished.Why);
        _cards.LiftPause(step.Builder);

        return records.Read();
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

    private void TellLeadOfWhatLanded(CheckStepFacts step, FinishedStep? finished, CheckPass pass)
    {
        if (finished is { HasLanded: true })
        {
            TellLead(step, $"A defect for the project: {step.Title} has landed with its review and tests not settled. {Found(pass)}");
        }
    }

    private void TellLead(CheckStepFacts step, string text)
    {
        if (!_cards.TellLead(step.Builder, text))
        {
            _cards.Tell(step.Builder, $"This project has no lead to tell, so tell the user: {text}", start: false);
        }
    }

    private static string Found(CheckPass pass)
    {
        List<string> lines = [$"Pass {pass.Pass} of review and tests found work to do."];

        lines.AddRange(pass.Review.Findings.Select(finding => $"- {finding.Id} ({finding.Kind}): {finding.Text}"));

        if (pass.Tests.Failed > 0)
        {
            lines.Add($"- {pass.Tests.Failed.ToString(CultureInfo.InvariantCulture)} of {pass.Tests.Run.ToString(CultureInfo.InvariantCulture)} tests failed: {pass.Tests.Failures}");
        }

        lines.AddRange(pass.Tests.FailingOnBase.Select(failure => $"- not counted: {failure.Line}"));
        lines.AddRange(pass.Tests.Scenarios.Where(scenario => !scenario.Passed)
            .Select(scenario => $"- hidden scenario {scenario.Name} failed: {scenario.Reason}"));

        return string.Join(Environment.NewLine, lines);
    }
}
