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
                Scenarios = [.. Reported.Scenarios.Select(verdict => verdict with { RecordedPassed = Of(recorded, verdict.Name)?.Passed })],
            };
        }
    }

    private IReadOnlyList<RecordedScenario> RecordedScenarios => Runs.ScenariosOn(Reported.Commit, Reported.PrimaryCommit);

    private string? Counts()
    {
        RecordedSuite suite = Runs.On(Reported.Commit);

        if (suite.Tests is not { } recorded)
        {
            return null;
        }

        if (recorded.HasCounts && (recorded.Run != Reported.Run || recorded.Failed != Reported.AllFailed))
        {
            return string.Create(CultureInfo.InvariantCulture,
                $"This disagrees with what Theseus recorded on {Reported.Commit}: {recorded.Figures}, where you say {Reported.Run:N0} run, {Reported.AllFailed:N0} failed. "
                + $"Give the recorded figures: run is every test that ran, without those skipped, and failed is every one that failed, those failing on the base commit or fixed since among them.");
        }

        return suite.BrokenOff is { } broken && Reported.AllFailed == 0
            ? $"This disagrees with what Theseus recorded: \"{broken.Command}\" on {Reported.Commit} ended as {broken.Figures}, though you report no failure. Run it again to its end, or report what failed."
            : null;
    }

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
                return $"This disagrees with what Theseus recorded: the hidden scenario {scenario.Name} {scenario.Words}. Report it as failed, or run it again if the run was at fault.";
            }
        }

        return RecordedScenarios.FirstOrDefault(scenario => !Reported.Scenarios.Any(verdict => Same(verdict.Name, scenario.Name))) is { } left
            ? $"Theseus recorded the hidden scenario {left.Name}, which {left.Words}, and your report leaves it out. Give its verdict too, under that name."
            : null;
    }

    private static RecordedScenario? Of(IEnumerable<RecordedScenario> recorded, string name) => recorded.FirstOrDefault(scenario => Same(scenario.Name, name));

    private static bool Same(string one, string other) => string.Equals(one.Trim(), other.Trim(), StringComparison.OrdinalIgnoreCase);
}
