using System.Globalization;

namespace Theseus.Model.Projects;

/// <summary>A Tests card's result, held against what Theseus recorded it running.</summary>
/// <param name="Reported">The result as the session gave it.</param>
/// <param name="Runs">What was recorded in this pass.</param>
public sealed record TestsClaim(TestsHalf Reported, RecordedRuns Runs)
{
    /// <summary>Why the result disagrees with a recorded run, with the recorded figures, or null when it does not.</summary>
    public string? Disagreement => Counts() ?? OtherCommits() ?? Scenarios();

    /// <summary>The result with what was recorded beside it.</summary>
    public TestsHalf Kept
    {
        get
        {
            IReadOnlyList<RecordedScenario> recorded = RecordedScenarios;

            return Reported with
            {
                Recorded = Runs.On(Reported.Commit).Tests,
                Scenarios = [.. Reported.Scenarios.Select(verdict => Of(recorded, verdict.Name) is { } run
                    ? verdict with { RecordedPassed = run.Passed, RecordedNote = run.Note }
                    : verdict)],
            };
        }
    }

    private IReadOnlyList<RecordedScenario> RecordedScenarios => Runs.ScenariosOn(Reported.Commit, Reported.PrimaryCommit);

    private string? Counts()
    {
        RecordedSuite suite = Runs.On(Reported.Commit);

        return CountsAgainst(suite) ?? BrokenOff(suite);
    }

    private string? CountsAgainst(RecordedSuite suite)
    {
        if (suite.Tests is not { } recorded)
        {
            return null;
        }

        // What commands with no result file ran is the session's word, so with any of those the recorded counts are the least there can be.
        bool agrees = recorded.Uncounted.Count == 0
            ? recorded.Run == Reported.Run && recorded.Failed == Reported.AllFailed
            : Reported.Run >= recorded.Run && Reported.AllFailed >= recorded.Failed;

        if (recorded.HasCounts && !agrees)
        {
            string uncounted = recorded.Uncounted.Count == 0
                ? string.Empty
                : " Add the tests of the commands with no counts, or run those again with --results <file>, naming the result file they write.";

            return string.Create(CultureInfo.InvariantCulture,
                $"This disagrees with what Theseus recorded on {Reported.Commit}: {recorded.Figures}, where you say {Reported.Run:N0} run, {Reported.AllFailed:N0} failed. "
                + $"Give the recorded figures: run is every test that ran, without those skipped, and failed is every one that failed, those failing on the base commit or fixed since among them.{uncounted}");
        }

        return null;
    }

    private string? BrokenOff(RecordedSuite suite) =>
        suite.BrokenOff is { } broken && Reported.AllFailed == 0
            ? $"This disagrees with what Theseus recorded: \"{broken.Command}\" on {Reported.Commit} ended as {broken.Figures}, though you report no failure. Run the same command again to its end, or report what failed. If the command itself was wrong, run the right one with --replaces {broken.Id}; the user is shown both."
            : null;

    private string? OtherCommits()
    {
        RecordedSuite onBase = Runs.On(Reported.BaseCommit);

        if (Reported.FailingOnBase.FirstOrDefault(failure => onBase.AlwaysPassed(failure.Test) == true) is { } passing)
        {
            return $"This disagrees with what Theseus recorded: {passing.Test} passed on the base commit {Reported.BaseCommit}, so it counts against the step. Put it in failures.";
        }

        RecordedSuite onPrimary = Runs.On(Reported.PrimaryCommit);

        return Reported.FixedSince.FirstOrDefault(each => onPrimary.AlwaysPassed(each.What) == false) is { } failing
            ? $"This disagrees with what Theseus recorded: {failing.What} failed on the primary at {Reported.PrimaryCommit}, so it is not fixed there."
            : null;
    }

    private string? Scenarios()
    {
        foreach (RecordedScenario scenario in RecordedScenarios.Where(scenario => !scenario.Passed))
        {
            if (Reported.Scenarios.LastOrDefault(verdict => Same(verdict.Name, scenario.Name)) is not { Passed: false })
            {
                return $"This disagrees with what Theseus recorded: the hidden scenario {scenario.Name} {scenario.Words}. Report it as failed. If the run was at fault, the same command run again replaces its result; "
                    + $"if the command was wrong, run the right one with --replaces {scenario.Runs.First(run => !run.Passed).Id}, and the user is told a run was replaced.";
            }
        }

        return RecordedScenarios.FirstOrDefault(scenario => !Reported.Scenarios.Any(verdict => Same(verdict.Name, scenario.Name))) is { } left
            ? $"Theseus recorded the hidden scenario {left.Name}, which {left.Words}, and your report leaves it out. Give its verdict too, under that name."
            : null;
    }

    private static RecordedScenario? Of(IEnumerable<RecordedScenario> recorded, string name) => recorded.FirstOrDefault(scenario => Same(scenario.Name, name));

    private static bool Same(string one, string other) => string.Equals(one.Trim(), other.Trim(), StringComparison.OrdinalIgnoreCase);
}
