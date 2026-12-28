using System.Security.Cryptography;
using System.Text;

namespace Theseus.Model.Locks;

/// <summary>
/// Records what runs through the lock script as it starts and ends, reading its counts from the runner's own result
/// files. Of a hidden scenario it keeps only the name, commit, exit code and counts, since any session can read the record.
/// </summary>
public sealed class TestRunRecorder
{
    private readonly TestRunBook _book;
    private readonly ITestResultFiles _files;
    private readonly Func<DateTimeOffset> _clock;
    private readonly Func<string, bool> _isChecking;

    /// <param name="isChecking">Whether a card, by its key, is a Tests or verifier card, whose runs a report is compared with.</param>
    public TestRunRecorder(TestRunBook book, ITestResultFiles files, Func<DateTimeOffset> clock, Func<string, bool> isChecking)
    {
        _book = book;
        _files = files;
        _clock = clock;
        _isChecking = isChecking;
    }

    /// <summary>Whether a card may run hidden scenarios.</summary>
    public bool MayRunScenarios(string? card) => card is not null && _isChecking(card);

    /// <summary>Why a ticket's run may not stand in the place of another, or null when it may.</summary>
    public string? CannotReplace(LockTicket ticket, RunStart start)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        ArgumentNullException.ThrowIfNull(start);

        if (start.Replaces is not { } replaced)
        {
            return null;
        }

        if (_book.Find(replaced) is not { } run || run.Card is null || run.Card != ticket.Card || run.Scenario != ticket.Scenario)
        {
            return $"This card recorded no run {replaced}{(ticket.Scenario is null ? string.Empty : " of this scenario")}, so there is nothing to replace.";
        }

        if (!run.IsOn(start.Commit ?? ticket.Commit ?? string.Empty))
        {
            return $"Run {replaced} was on commit {run.Commit}, so only a run on that commit replaces it.";
        }

        if (run.Scenario is null && start.HasUncommittedChanges)
        {
            return $"Files here differ from the commit, so this run would not count and cannot replace run {replaced}.";
        }

        return run.Scenario is null && !run.BrokeOff
            ? $"Run {replaced} ran its tests to the end ({run.Figures}), so its result stands."
            : null;
    }

    /// <summary>Records that a ticket's command has started.</summary>
    public void Started(LockTicket ticket, RunStart start) => _book.Record(Begun(ticket, start));

    /// <summary>Records how a ticket's command ended.</summary>
    /// <returns>The run, or null when it could not be written.</returns>
    public TestRun? Ended(LockTicket ticket, int exitCode, IReadOnlyList<string> resultFiles)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        ArgumentNullException.ThrowIfNull(resultFiles);

        List<(string Path, IReadOnlyList<SuiteResult> Suites)> read =
        [
            .. resultFiles.Select(path => (Path: path, Suites: _files.Read(path) is { } text ? new TestResultFile(text).Suites : null))
                .Where(file => file.Suites is not null).Select(file => (file.Path, file.Suites!)),
        ];
        TestRun run = (_book.Find(IdOf(ticket)) ?? Begun(ticket, new RunStart(ticket.Command, ticket.Commit, HasUncommittedChanges: false))) with
        {
            EndedUtc = _clock(),
            ExitCode = exitCode,
            ResultFiles = ticket.Scenario is null ? [.. read.Select(file => Path.GetFileName(file.Path))] : [],
            Suites = read.Count == 0 ? null : [.. read.SelectMany(file => file.Suites).Select(suite => Kept(Placed(suite, ticket), ticket))],
        };

        return _book.Record(run) ? run : null;
    }

    // A JUnit file names no assembly, so tests of the same name run in two folders would otherwise count as one.
    private static SuiteResult Placed(SuiteResult suite, LockTicket ticket) =>
        suite.Assembly.Length == 0 ? suite with { Assembly = Path.TrimEndingDirectorySeparator(ticket.WorkingDirectory ?? string.Empty) } : suite;

    private SuiteResult Kept(SuiteResult suite, LockTicket ticket) =>
        ticket.Scenario is not null ? suite.CountsOnly : MayRunScenarios(ticket.Card) ? suite : suite.WithoutTests;

    private TestRun Begun(LockTicket ticket, RunStart start)
    {
        string? command = start.Command ?? ticket.Command;

        return new TestRun(IdOf(ticket), ticket.Card, ticket.Purpose, start.Commit ?? ticket.Commit, start.HasUncommittedChanges,
            ticket.Scenario is null ? command : ticket.Command, Hash($"{ticket.WorkingDirectory} {command}"), _clock())
        {
            Scenario = ticket.Scenario,
            Replaces = start.Replaces,
        };
    }

    // The token itself is a secret of whoever asked, so the record holds only a hash of it.
    private static string IdOf(LockTicket ticket) => Hash(ticket.Token);

    private static string Hash(string text) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)))))[..16];
}
