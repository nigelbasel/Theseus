using Theseus.Model.Persistence;

namespace Theseus.Model.Running;

internal sealed class RunsCutShort(
    IRunLedger ledger,
    JsonLinesLog<RunUnderWay> begun,
    Func<Guid, RunOutput> outputOf,
    Func<int, string?> startOf,
    Func<int, bool> end,
    Action<Exception, string> warn)
{
    private readonly Lock _gate = new();
    private readonly HashSet<Guid> _ours = [];
    private readonly Dictionary<string, int> _stillGoing = new(StringComparer.OrdinalIgnoreCase);

    public void Began(HeadlessRun run, int processId)
    {
        lock (_gate)
        {
            _ours.Add(run.Start.RunId);

            try
            {
                begun.Append(new RunUnderWay(run.Start, run.StartedUtc, processId, startOf(processId)));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                warn(exception, $"Should Theseus close, the headless run of {run.Start.Workstream} will not be recorded");
            }
        }
    }

    public int? ProcessStillGoingFor(string workstream)
    {
        lock (_gate)
        {
            return _stillGoing.TryGetValue(workstream, out int process) ? process : null;
        }
    }

    public void RecordEach(Action<RunRecord> recorded)
    {
        lock (_gate)
        {
            _stillGoing.Clear();

            foreach (RunUnderWay run in Left())
            {
                // One run's failure must not keep the others from being recorded, or a card from starting.
                try
                {
                    Record(run, recorded);
                }
                catch (Exception exception)
                {
                    warn(exception, $"Could not record the headless run of {run.Start.Workstream} that was going when Theseus closed");
                }
            }
        }
    }

    private List<RunUnderWay> Left()
    {
        try
        {
            HashSet<Guid> known = [.. ledger.Read().Select(run => run.RunId), .. _ours];

            return [.. begun.Read().Where(run => run.Start is { Workstream: not null } start && known.Add(start.RunId))];
        }
        catch (Exception exception)
        {
            warn(exception, "Could not read which headless runs were going when Theseus closed");

            return [];
        }
    }

    private void Record(RunUnderWay run, Action<RunRecord> recorded)
    {
        if (!HasEnded(run))
        {
            _stillGoing[run.Start.Workstream] = run.ProcessId;

            return;
        }

        HeadlessRun replayed = new(run.Start, new NoInput(), run.StartedUtc);
        RunOutput output = outputOf(run.Start.RunId);

        foreach (string line in output.Lines)
        {
            replayed.Observe(line);
        }

        RunRecord record = replayed.CutShort(output.LastWrittenUtc ?? run.StartedUtc);
        ledger.Append(record);
        recorded(record);
    }

    private bool HasEnded(RunUnderWay run)
    {
        if (!IsGoing(run))
        {
            return true;
        }

        try
        {
            if (end(run.ProcessId))
            {
                return true;
            }
        }
        catch (Exception exception)
        {
            warn(exception, $"Could not end process {run.ProcessId}, the headless run of {run.Start.Workstream} that Theseus left going when it closed");
        }

        return !IsGoing(run);
    }

    private bool IsGoing(RunUnderWay run) => run.ProcessStart is { } started && startOf(run.ProcessId) == started;
}
