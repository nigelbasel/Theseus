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

    /// <summary>Creates the recorder.</summary>
    /// <param name="book">Where runs are kept.</param>
    /// <param name="files">Reads result files.</param>
    /// <param name="clock">The time now.</param>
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

    /// <summary>Records that a ticket's command has started.</summary>
    public void Started(LockTicket ticket, RunStart start) => _book.Record(Begun(ticket, start));

    /// <summary>Records how a ticket's command ended.</summary>
    /// <param name="ticket">The ticket it ran under.</param>
    /// <param name="exitCode">Its exit code.</param>
    /// <param name="resultFiles">The result files its runner wrote.</param>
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
            ResultFiles = ticket.Scenario is null ? [.. read.Select(file => file.Path)] : [],
            Suites = read.Count == 0 ? null : [.. read.SelectMany(file => file.Suites).Select(suite => Kept(suite, ticket))],
        };

        return _book.Record(run) ? run : null;
    }

    private SuiteResult Kept(SuiteResult suite, LockTicket ticket) =>
        ticket.Scenario is not null ? suite.CountsOnly : MayRunScenarios(ticket.Card) ? suite : suite.WithoutTests;

    private TestRun Begun(LockTicket ticket, RunStart start)
    {
        string? command = start.Command ?? ticket.Command;

        return new TestRun(IdOf(ticket), ticket.Card, ticket.Purpose, start.Commit ?? ticket.Commit, start.HasUncommittedChanges,
            ticket.Scenario is null ? command : ticket.Command, Hash(command ?? string.Empty), _clock()) { Scenario = ticket.Scenario };
    }

    // The token itself is a secret of whoever asked, so the record holds only a hash of it.
    private static string IdOf(LockTicket ticket) => Hash(ticket.Token);

    private static string Hash(string text) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)))))[..16];
}
