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
    /// Each hidden scenario it ran on the commit tested; where it ran a command again on the primary as it now stands, that
    /// result stands in the place of the command's own.
    /// </summary>
    public IReadOnlyList<RecordedScenario> ScenariosOn(string commit, string primaryCommit)
    {
        // Those on the primary come last, so that they are the latest of their commands.
        return Grouped([.. _runs.Where(run => run.IsOn(commit) && !run.IsOn(primaryCommit)), .. _runs.Where(run => run.IsOn(primaryCommit))]);
    }

    private static List<RecordedScenario> Grouped(IReadOnlyList<TestRun> runs)
    {
        HashSet<string> replaced = [.. runs.Select(run => run.Replaces).OfType<string>()];

        return
        [
            .. runs.Where(run => run.Scenario is not null).GroupBy(run => run.Scenario!, StringComparer.OrdinalIgnoreCase)
                .Select(scenario => new RecordedScenario(scenario.Key,
                    [.. scenario.GroupBy(run => run.CommandKey, StringComparer.Ordinal).Select(same => same.Last()).Where(run => !replaced.Contains(run.Id))],
                    scenario.Count(run => replaced.Contains(run.Id)),
                    scenario.Count(run => !replaced.Contains(run.Id) && PassedWhenRunAgain(run, scenario)))),
        ];
    }

    private static bool PassedWhenRunAgain(TestRun run, IEnumerable<TestRun> scenario) =>
        !run.Passed && run.Commit is { } commit
        && scenario.Any(later => later.Passed && later.StartedUtc > run.StartedUtc && later.CommandKey == run.CommandKey && later.IsOn(commit));
}
