using Theseus.Model.Locks;

namespace Theseus.Model.Projects;

/// <summary>What Theseus recorded a checking card running, which its report is held against.</summary>
public sealed class RecordedRuns
{
    private readonly IReadOnlyList<TestRun> _runs;

    /// <summary>The card's runs since a moment, such as the end of its pass before.</summary>
    /// <param name="runs">The card's runs, in the order they started.</param>
    /// <param name="since">When the pass before was recorded, or null.</param>
    public RecordedRuns(IReadOnlyList<TestRun> runs, DateTimeOffset? since = null) =>
        _runs = since is { } start ? [.. runs.Where(run => run.StartedUtc > start)] : runs;

    /// <summary>The runs that count on a commit.</summary>
    public RecordedSuite On(string commit) => new(_runs, commit);

    /// <summary>Each hidden scenario it ran, on any commit.</summary>
    public IReadOnlyList<RecordedScenario> Scenarios => Grouped(_runs);

    /// <summary>
    /// Each hidden scenario it ran on the commit tested; where it ran one again on the primary as it now stands, that result
    /// stands in its place.
    /// </summary>
    public IReadOnlyList<RecordedScenario> ScenariosOn(string commit, string primaryCommit)
    {
        IReadOnlyList<RecordedScenario> onPrimary = Grouped(_runs.Where(run => run.IsOn(primaryCommit)));

        return
        [
            .. onPrimary,
            .. Grouped(_runs.Where(run => run.IsOn(commit)))
                .Where(scenario => !onPrimary.Any(again => string.Equals(again.Name, scenario.Name, StringComparison.OrdinalIgnoreCase))),
        ];
    }

    private List<RecordedScenario> Grouped(IEnumerable<TestRun> runs)
    {
        HashSet<string> replaced = [.. _runs.Select(run => run.Replaces).OfType<string>()];

        return
        [
            .. runs.Where(run => run.Scenario is not null).GroupBy(run => run.Scenario!, StringComparer.OrdinalIgnoreCase)
                .Where(scenario => scenario.Any(run => !replaced.Contains(run.Id)))
                .Select(scenario => new RecordedScenario(scenario.Key,
                    [.. scenario.Where(run => !replaced.Contains(run.Id)).GroupBy(run => run.CommandKey, StringComparer.Ordinal).Select(same => same.Last())],
                    scenario.Count(run => replaced.Contains(run.Id)))),
        ];
    }
}
