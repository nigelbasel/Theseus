using System.Globalization;
using Theseus.Model.Locks;

namespace Theseus.Model.Projects;

/// <summary>
/// The runs of a Tests card on one commit that count towards its report: the latest of each command, on the commit as it
/// is, hidden scenarios apart.
/// </summary>
public sealed class RecordedSuite
{
    private readonly IReadOnlyList<TestRun> _all;
    private readonly IReadOnlyList<TestRun> _counted;

    /// <summary>The runs that count.</summary>
    /// <param name="runs">The card's runs in this pass, in the order they started.</param>
    /// <param name="commit">The commit.</param>
    public RecordedSuite(IEnumerable<TestRun> runs, string commit)
    {
        _all = [.. runs.Where(run => run.Scenario is null && !run.HasUncommittedChanges && run.IsOn(commit))];
        _counted = [.. _all.GroupBy(run => run.CommandKey, StringComparer.Ordinal).Select(same => same.Last()).Where(run => !IsSettled(run))];
    }

    /// <summary>What was recorded, or null when no run counts.</summary>
    public RecordedTests? Tests => _counted.Count == 0
        ? null
        : new RecordedTests(HasCounts ? Most(suite => suite.Tests) : null, HasCounts ? Most(suite => suite.FailedTests) : null, [.. EarlierFailures, .. SetAside],
            [.. _counted.Where(run => run.Suites is null).Select(run => $"\"{run.Command}\" ({(run.ExitCode is { } exit ? $"exit {exit}" : "not finished")})")]);

    /// <summary>A run that was cut off, or ended with an error no failing test explains, and that nothing since has made good; or null.</summary>
    public TestRun? BrokenOff => _counted.FirstOrDefault(run => run.BrokeOff);

    /// <summary>Whether a test ran and passed every time; null when it never ran, or not in a run that kept its tests.</summary>
    /// <param name="test">The test's full name, with its case when it has cases.</param>
    public bool? AlwaysPassed(string test)
    {
        TestName name = new(test);
        List<SuiteResult> ran = [.. _all.SelectMany(run => run.Suites ?? []).Where(suite => suite.Tests.Contains(name.Key, StringComparer.Ordinal))];

        return ran.Count == 0 ? null : !ran.Any(suite => suite.FailedTests.Contains(name.Full.Trim(), StringComparer.Ordinal));
    }

    private bool HasCounts => _counted.Any(run => run.Suites is not null);

    private IEnumerable<string> EarlierFailures => _all.Except(_counted).Where(run => run.Failed > 0)
        .Select(run => string.Create(CultureInfo.InvariantCulture, $"an earlier run had {run.Failed:N0} of {run.Executed:N0} fail: {string.Join(", ", run.Suites!.SelectMany(suite => suite.FailedTests).Take(3))}"));

    private IEnumerable<string> SetAside => _all.Where(IsSettled)
        .Select(run => $"\"{run.Command}\" ended as {run.Figures}, and a later run stands in its place");

    // A run that broke off stands until its command is run again, a later run covers every test it is known to have run, or
    // the session says which run replaces it. One that ran no test it can name is covered by nothing.
    private bool IsSettled(TestRun run) =>
        run.BrokeOff && _all.Any(later => later.StartedUtc > run.StartedUtc
            && (later.Replaces == run.Id || (!later.BrokeOff && Covers(later, run))));

    private static bool Covers(TestRun later, TestRun run) => Keys(run) is { Count: > 0 } ran && ran.All(Keys(later).Contains);

    private static HashSet<(string Assembly, string Test)> Keys(TestRun run) =>
        [.. (run.Suites ?? []).SelectMany(suite => suite.Tests.Select(test => (suite.Assembly.ToUpperInvariant(), test)))];

    // A test two commands ran counts once; one name used by several cases counts as often as it did in the run that has most.
    private int Most(Func<SuiteResult, IEnumerable<string>> tests) => _counted
        .SelectMany(run => (run.Suites ?? []).SelectMany(suite => tests(suite).Select(test => (Assembly: suite.Assembly.ToUpperInvariant(), Test: test)))
            .GroupBy(each => each).Select(same => (same.Key, Count: same.Count())))
        .GroupBy(each => each.Key).Sum(same => same.Max(each => each.Count));
}
