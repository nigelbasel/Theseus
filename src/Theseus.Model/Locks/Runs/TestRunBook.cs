using Theseus.Model.Persistence;

namespace Theseus.Model.Locks;

/// <summary>
/// <c>test-runs.jsonl</c>: every command run through the lock script, a line when it starts and another when it ends.
/// A run with no second line did not finish. Only Theseus writes it.
/// </summary>
public sealed class TestRunBook
{
    private readonly JsonLinesLog<TestRun> _log;
    private readonly Lock _gate = new();

    /// <summary>Opens the book over its file.</summary>
    public TestRunBook(string filePath) => _log = new JsonLinesLog<TestRun>(filePath, onlyWriter: true);

    /// <summary>Records a run as it now stands; whether it was written.</summary>
    public bool Record(TestRun run)
    {
        ArgumentNullException.ThrowIfNull(run);

        lock (_gate)
        {
            return _log.Append(run);
        }
    }

    /// <summary>A run by its id, or null.</summary>
    public TestRun? Find(string id) => All().LastOrDefault(run => run.Id == id);

    /// <summary>A card's runs, in the order they started, each as it last stood.</summary>
    public IReadOnlyList<TestRun> Of(string card) =>
    [
        .. All().Where(run => string.Equals(run.Card, card, StringComparison.OrdinalIgnoreCase))
            .GroupBy(run => run.Id, StringComparer.Ordinal).Select(lines => lines.Last()).OrderBy(run => run.StartedUtc),
    ];

    /// <summary>Reads the file, so that no later question of the book waits for the disk.</summary>
    public void Load() => All();

    private IReadOnlyList<TestRun> All()
    {
        lock (_gate)
        {
            return _log.Read();
        }
    }
}
