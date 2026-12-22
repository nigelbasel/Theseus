using Theseus.Model.Persistence;

namespace Theseus.Model.Locks;

/// <summary>
/// <c>test-runs.jsonl</c>: every command run through the lock script, a line when it starts and another when it ends.
/// A run with no second line did not finish. Only Theseus writes it. Which tests ran makes a line long, so it is kept for
/// the latest runs alone, and the file is written afresh without the rest from time to time.
/// </summary>
public sealed class TestRunBook
{
    /// <summary>How many runs keep which tests they ran: far more than the checks under way at one time make.</summary>
    public const int RunsWithTests = 200;

    private const int LinesBetweenRewrites = 500;

    private readonly string _filePath;
    private readonly JsonLinesLog<TestRun> _log;
    private readonly Lock _gate = new();
    private List<TestRun>? _runs;
    private int _linesSinceRewrite;

    /// <summary>Opens the book over its file.</summary>
    public TestRunBook(string filePath)
    {
        _filePath = filePath;
        _log = new JsonLinesLog<TestRun>(filePath);
    }

    /// <summary>Records a run as it now stands; whether it was written.</summary>
    public bool Record(TestRun run)
    {
        ArgumentNullException.ThrowIfNull(run);

        lock (_gate)
        {
            List<TestRun> runs = Runs();

            if (!_log.Append(run))
            {
                return false;
            }

            Put(runs, run);
            Trim(runs);

            if (++_linesSinceRewrite >= LinesBetweenRewrites)
            {
                Rewrite(runs);
            }

            return true;
        }
    }

    /// <summary>A run by its id, or null.</summary>
    public TestRun? Find(string id)
    {
        lock (_gate)
        {
            return Runs().LastOrDefault(run => run.Id == id);
        }
    }

    /// <summary>A card's runs, in the order they started, each as it last stood.</summary>
    public IReadOnlyList<TestRun> Of(string card)
    {
        lock (_gate)
        {
            return [.. Runs().Where(run => string.Equals(run.Card, card, StringComparison.OrdinalIgnoreCase)).OrderBy(run => run.StartedUtc)];
        }
    }

    /// <summary>Reads the file, so that no later question of the book waits for the disk.</summary>
    public void Load()
    {
        lock (_gate)
        {
            Runs();
        }
    }

    private List<TestRun> Runs()
    {
        if (_runs is not null)
        {
            return _runs;
        }

        // A log of its own, so that the lines it holds on to go once they are read.
        IReadOnlyList<TestRun> lines = new JsonLinesLog<TestRun>(_filePath).Read();
        List<TestRun> runs = [.. lines.GroupBy(run => run.Id, StringComparer.Ordinal).Select(same => same.Last())];
        _runs = runs;

        if (Trim(runs))
        {
            Rewrite(runs);
        }

        return runs;
    }

    private static void Put(List<TestRun> runs, TestRun run)
    {
        int index = runs.FindLastIndex(each => each.Id == run.Id);

        if (index < 0)
        {
            runs.Add(run);
        }
        else
        {
            runs[index] = run;
        }
    }

    private static bool Trim(List<TestRun> runs)
    {
        List<int> withTests = [.. Enumerable.Range(0, runs.Count).Where(index => runs[index].Suites?.Any(suite => suite.Tests.Count > 0) == true)];

        foreach (int index in withTests.SkipLast(RunsWithTests))
        {
            runs[index] = runs[index].WithoutTests;
        }

        return withTests.Count > RunsWithTests;
    }

    private void Rewrite(List<TestRun> runs)
    {
        _linesSinceRewrite = 0;
        _log.Shorten(runs);
    }
}
