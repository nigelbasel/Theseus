using System.Text;
using Theseus.Model.Abstractions;
using Theseus.Model.Budgets;
using Theseus.Model.Diagnostics;
using Theseus.Model.Domain;
using Theseus.Model.Launching;
using Theseus.Model.Persistence;
using Theseus.Model.Settings;

namespace Theseus.Model.Running;

/// <summary>
/// Runs cards headless: checks a card's breaker and budgets before it starts, holds the machine-wide cap and the queue
/// behind it, keeps every line a run writes, records each ended run in the ledger, and judges the breakers after it
/// . It starts only what it is handed; nothing here decides that a card should run.
/// </summary>
public sealed class HeadlessRunner
{
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    private readonly IRunLedger _ledger;
    private readonly Func<TheseusSettings> _settings;
    private readonly IClock _clock;
    private readonly Func<ProcessStartRequest, Action<string>, Action<int>, IHeadlessProcess> _start;
    private readonly string _logFolder;
    private readonly JsonLinesLog<RunUnderWay> _begun;
    private readonly Lazy<int> _cutShort;
    private readonly TimeZoneInfo _zone;
    private readonly Lock _gate = new();
    private readonly Dictionary<string, Active> _active = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, HeadlessSubmission> _waiting = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, RunRecord> _last = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _lastLogs = new(StringComparer.OrdinalIgnoreCase);

    // Cards between leaving the queue (or ending a run that is resumed for its handoff) and their process starting: a
    // stop or an Open in a tab in that window cancels the start instead of being lost.
    private readonly HashSet<string> _starting = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _cancelled = new(StringComparer.OrdinalIgnoreCase);
    private readonly HeadlessQueue _queue;

    /// <summary>Creates the runner.</summary>
    /// <param name="ledger">Where ended runs are recorded.</param>
    /// <param name="settings">The settings in force, read at each decision.</param>
    /// <param name="clock">The clock.</param>
    /// <param name="start">Starts a run's process, calling back with each stdout line and then its exit code.</param>
    /// <param name="logFolder">Where each run's output is kept, one file per run.</param>
    /// <param name="zone">The zone whose calendar day the day limits count in.</param>
    public HeadlessRunner(
        IRunLedger ledger,
        Func<TheseusSettings> settings,
        IClock clock,
        Func<ProcessStartRequest, Action<string>, Action<int>, IHeadlessProcess> start,
        string logFolder,
        TimeZoneInfo? zone = null)
    {
        _ledger = ledger;
        _settings = settings;
        _clock = clock;
        _start = start;
        _logFolder = logFolder;
        _begun = new JsonLinesLog<RunUnderWay>(Path.Combine(logFolder, "begun.jsonl"));
        _cutShort = new Lazy<int>(RecordCutShort);
        _zone = zone ?? TimeZoneInfo.Local;
        _queue = new HeadlessQueue(settings().MaxHeadlessRuns);

        foreach (RunRecord? record in ledger.Read().Where(record => !record.IsHandoffRun))
        {
            _last[record.Workstream] = record;
        }
    }

    /// <summary>Raised, on any thread, whenever a run starts, writes a line, queues or ends.</summary>
    public event Action? Changed;

    /// <summary>Told each run as the ledger records it.</summary>
    public Action<RunRecord>? Ended { get; set; }

    /// <summary>Told a card's key and the breaker that tripped on it; the board pauses the card and shows the wait.</summary>
    public Action<string, BreakerTrip>? Tripped { get; set; }

    /// <summary>Told a queued card's key and why it could not start when its turn came.</summary>
    public Action<string, string>? Refused { get; set; }

    /// <summary>Reads a card's repositories' HEAD commits, before and after a run, to see whether it committed.</summary>
    public Func<IEnumerable<string>, IReadOnlyDictionary<string, string>> Heads { get; set; } = RunProgress.Heads;

    public Func<int, string?> StartOf { get; init; } = _ => null;

    public Action<int> EndLeftBehind { get; init; } = _ => { };

    /// <summary>
    /// Runs a run's process start and each write to its stdin away from the caller, so a child slow to start or to read
    /// holds up neither the window's thread that submitted it nor the run's lock.
    /// </summary>
    public Action<Action> InBackground { get; init; } = work => Task.Run(work);

    /// <summary>How many headless runs are going.</summary>
    public int Running => _queue.Running;

    /// <summary>How many are waiting for a slot.</summary>
    public int Queued => _queue.Queued;

    /// <summary>Why a card may not start headless now, or null when it may: a tripped breaker, or a day's budget spent.</summary>
    public string? Refusal(Workstream workstream) => Block(workstream) switch
    {
        null => null,
        { Reason: RefusalReason.BreakerTripped } block => $"{block.Title}: {block.Detail}",
        var block => $"{block.Title}: {block.Detail}",
    };

    /// <summary>
    /// The tripped breaker or spent limit that refuses a card's start now, or null: what the board says where Start was
    /// pressed, with the action that clears it.
    /// </summary>
    public StartBlock? Block(Workstream workstream)
    {
        ArgumentNullException.ThrowIfNull(workstream);

        if (workstream.Breaker is { } trip)
        {
            return new StartBlock(workstream.Key, workstream.Title, RefusalReason.BreakerTripped, trip.Said);
        }

        BudgetVerdict verdict = Budget(workstream);

        return verdict.Allowed ? null : new StartBlock(workstream.Key, workstream.Title, RefusalReason.BudgetReached, verdict.Detail ?? "its budget is spent");
    }

    /// <summary>Starts a card's run now if a slot is free, or queues it.</summary>
    /// <returns>Null when a slot was free and it is starting; otherwise its place in the queue.</returns>
    public int? Submit(HeadlessSubmission submission)
    {
        ArgumentNullException.ThrowIfNull(submission);

        string key = submission.Workstream.Key;
        _queue.Cap = _settings().MaxHeadlessRuns;

        int? position;

        lock (_gate)
        {
            position = _queue.Enter(key);

            if (position is not null)
            {
                _waiting[key] = submission;
            }
            else
            {
                _starting.Add(key);
            }
        }

        if (position is null)
        {
            InBackground(() => Begin(submission, isHandoffRun: false));
        }
        else
        {
            TheseusLog.Information("Queued the headless run of {Workstream}: place {Position}", key, position);

            // A cap raised since the queue formed leaves slots free that no run's end would fill.
            Pump();
            position = _queue.PositionOf(key);
        }

        Raise();

        return position;
    }

    /// <summary>Whether a card has a run going or queued.</summary>
    public bool Holds(string workstream) => _queue.Holds(workstream);

    /// <summary>Whether a session is a headless run going now.</summary>
    public bool IsHeadless(string? sessionId)
    {
        lock (_gate)
        {
            return sessionId is not null && _active.Values.Any(active => string.Equals(active.Run.Start.SessionId, sessionId, StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>What a card's face shows of its headless runs, or null when it has had none.</summary>
    public HeadlessCardState? StateOf(string workstream)
    {
        lock (_gate)
        {
            _last.TryGetValue(workstream, out RunRecord? last);
            _lastLogs.TryGetValue(workstream, out string? lastLog);

            if (_active.TryGetValue(workstream, out Active? active))
            {
                HeadlessRun run = active.Run;

                return new HeadlessCardState(true, null, run.StartedUtc, run.LastLine, run.Tokens, run.CostUsd, last, active.LogPath);
            }

            if (_queue.PositionOf(workstream) is { } position)
            {
                return new HeadlessCardState(false, position, null, null, RunTokens.None, null, last, lastLog);
            }

            return last is null ? null : new HeadlessCardState(false, null, null, null, last.Tokens, last.CostUsd, last, lastLog);
        }
    }

    /// <summary>Asks a card's headless run to write its handoff and stop: the owner's Stop.</summary>
    /// <returns>Whether the request reached a run whose turn was going; false when none was.</returns>
    public bool AskToStop(string workstream)
    {
        lock (_gate)
        {
            if (_waiting.Remove(workstream))
            {
                _queue.Leave(workstream);
                Raise();

                return true;
            }

            if (_starting.Contains(workstream))
            {
                _cancelled.Add(workstream);

                return true;
            }

            if (!_active.TryGetValue(workstream, out Active? active))
            {
                return false;
            }

            lock (active)
            {
                return active.Run.AskToStop();
            }
        }
    }

    /// <summary>Ends a card's run at once for Open in a tab, and completes when its process has exited.</summary>
    public Task InterruptAsync(string workstream)
    {
        lock (_gate)
        {
            if (_waiting.Remove(workstream))
            {
                _queue.Leave(workstream);
                Raise();

                return Task.CompletedTask;
            }

            if (_starting.Contains(workstream))
            {
                _cancelled.Add(workstream);

                return Task.CompletedTask;
            }

            if (!_active.TryGetValue(workstream, out Active? active))
            {
                return Task.CompletedTask;
            }

            lock (active)
            {
                active.Run.Interrupt(RunOutcome.Interrupted, _clock.UtcNow);
                active.OwnerTookOver = true;
            }

            return active.Exited.Task;
        }
    }

    /// <summary>Told every Theseus tool call, so a run that writes a record counts as making progress.</summary>
    public void ToolCalled(string sessionId, string tool)
    {
        if (!RunProgress.RecordTools.Contains(tool))
        {
            return;
        }

        lock (_gate)
        {
            foreach (Active? active in _active.Values.Where(active => string.Equals(active.Run.Start.SessionId, sessionId, StringComparison.OrdinalIgnoreCase)))
            {
                active.RecordCalls++;
            }
        }
    }

    /// <summary>Checks every run going against its limits; called every few seconds.</summary>
    public void Tick()
    {
        List<Active> active;

        lock (_gate)
        {
            active = [.. _active.Values];
        }

        DateTimeOffset now = _clock.UtcNow;

        foreach (Active each in active)
        {
            HeadlessRunAction action;

            // The tick runs on the window's thread: a run busy with its output is checked on the next tick, not waited for.
            if (!Monitor.TryEnter(each))
            {
                continue;
            }

            try
            {
                action = each.Run.Tick(now);
            }
            finally
            {
                Monitor.Exit(each);
            }

            if (action == HeadlessRunAction.EndProcess)
            {
                TheseusLog.Warning("Ending the headless run of {Workstream} ({Run}): it began no session in time, or would not exit after its interrupt",
                    each.Run.Start.Workstream, each.Run.Start.RunId);
                each.Process?.End();
            }
        }

        if (active.Count > 0)
        {
            Raise();
        }
    }

    public void RecordRunsCutShort() => _ = _cutShort.Value;

    private int RecordCutShort()
    {
        HashSet<Guid> recorded = [.. _ledger.Read().Select(run => run.RunId)];
        List<RunUnderWay> left = [.. _begun.Read().Where(run => !recorded.Contains(run.Start.RunId))];

        foreach (RunUnderWay run in left)
        {
            EndIfStillGoing(run);
            Record(run);
        }

        return left.Count;
    }

    private void EndIfStillGoing(RunUnderWay run)
    {
        if (run.ProcessStart is null || StartOf(run.ProcessId) != run.ProcessStart)
        {
            return;
        }

        try
        {
            TheseusLog.Information("Ending process {Process}, the headless run of {Workstream} that Theseus left behind when it closed",
                run.ProcessId, run.Start.Workstream);
            EndLeftBehind(run.ProcessId);
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or System.ComponentModel.Win32Exception or AggregateException)
        {
            TheseusLog.Warning(exception, "Could not end process {Process}", run.ProcessId);
        }
    }

    private void Record(RunUnderWay run)
    {
        string log = LogOf(run.Start.RunId);
        HeadlessRun replayed = new(run.Start, new NoInput(), run.StartedUtc);
        RunRecord record;

        try
        {
            bool hasOutput = File.Exists(log);

            foreach (string line in hasOutput ? File.ReadLines(log, Utf8) : [])
            {
                replayed.Observe(line);
            }

            record = replayed.CutShort(hasOutput ? File.GetLastWriteTimeUtc(log) : run.StartedUtc);
            _ledger.Append(record);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            TheseusLog.Error(exception, "Could not record the headless run of {Workstream} that was going when Theseus closed", run.Start.Workstream);

            return;
        }

        lock (_gate)
        {
            _lastLogs[record.Workstream] = log;

            if (!record.IsHandoffRun)
            {
                _last[record.Workstream] = record;
            }
        }

        TheseusLog.Information("Recorded the headless run of {Workstream} that was going when Theseus closed: cost {Cost}, {Tokens} tokens",
            record.Workstream, record.CostUsd is { } cost ? Money.Usd(cost) : "not reported", record.Tokens.Counted);
        Ended?.Invoke(record);
        Raise();
    }

    private string LogOf(Guid runId) => Path.Combine(_logFolder, $"{runId:N}.jsonl");

    private BudgetVerdict Budget(Workstream workstream) =>
        DayBudget.Check(_settings().BudgetsFor(workstream.Project), _ledger.Read(), workstream.Key, workstream.Project,
            _clock.UtcNow, _zone);

    private void Begin(HeadlessSubmission submission, bool isHandoffRun, string? handoffPrompt = null)
    {
        string key = submission.Workstream.Key;

        lock (_gate)
        {
            _starting.Add(key);
        }

        Active? active;
        ProcessStartRequest? request;

        RecordRunsCutShort();

        try
        {
            (active, request) = Prepare(submission, isHandoffRun, handoffPrompt);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            TheseusLog.Warning(exception, "The headless run of {Workstream} could not be prepared", key);
            Refused?.Invoke(key, $"{submission.Workstream.Title} could not start headless: {exception.Message}");
            (active, request) = (null, null);
        }

        bool cancelled;

        lock (_gate)
        {
            _starting.Remove(key);
            cancelled = _cancelled.Remove(key);

            if (active is not null && !cancelled)
            {
                _active[key] = active;
                _lastLogs[key] = active.LogPath;
            }
        }

        if (active is null || request is null || cancelled)
        {
            if (cancelled)
            {
                TheseusLog.Information("Did not start the headless run of {Workstream}: it was stopped or opened in a tab as it was starting", key);
            }

            Release(key);

            return;
        }

        try
        {
            IHeadlessProcess process = _start(request, line => Line(active, line), code => Exited(active, code));
            active.Process = process;
            active.Input.Attach(process);
            _begun.Append(new RunUnderWay(active.Run.Start, active.Run.StartedUtc, process.ProcessId, StartOf(process.ProcessId)));

            TheseusLog.Information(
                "Started {Workstream} headless as {Mode}: run {Run}, session {Session}, process {Process}, cost cap {Cap}, log {Log}",
                key, active.Mode, active.Run.Start.RunId, active.Run.Start.SessionId, process.ProcessId,
                active.Run.Start.Limits.CostUsd is { } cap ? Money.Usd(cap) : "none", active.LogPath);
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception or IOException)
        {
            TheseusLog.Warning(exception, "The headless run of {Workstream} would not start", key);
            active.StartError = exception.Message;
            Exited(active, -1);

            return;
        }

        lock (active)
        {
            active.Run.Begin(active.Prompt);
        }
    }

    // Everything a run needs before its process starts; null when its budget refuses it. Nothing here is visible to the
    // board until Begin publishes it, with its run already made.
    private (Active?, ProcessStartRequest?) Prepare(HeadlessSubmission submission, bool isHandoffRun, string? handoffPrompt)
    {
        Workstream workstream = submission.Workstream;
        TheseusSettings settings = _settings();
        RunLimits limits;

        if (isHandoffRun)
        {
            decimal allowance = settings.BudgetsFor(workstream.Project).HandoffAllowanceUsd;
            limits = new RunLimits(allowance, null, TimeSpan.FromMinutes(30), BudgetLimit.RunCost, allowance, 100);
        }
        else if (Budget(workstream) is { Limits: { } allowed })
        {
            limits = allowed;
        }
        else
        {
            string detail = Refusal(workstream) ?? "its budget is spent";
            TheseusLog.Information("Did not start the headless run of {Workstream}: {Detail}", workstream.Key, detail);
            Refused?.Invoke(workstream.Key, detail);

            return (null, null);
        }

        LaunchSpec spec = submission.Spec with { Headless = true, MaxBudgetUsd = limits.CostUsd is { } cost ? Math.Max(0.01m, cost) : null };

        if (isHandoffRun)
        {
            spec = spec with { Mode = LaunchMode.Resume, Prompt = handoffPrompt ?? submission.StopText };
        }

        HeadlessRunStart start = new HeadlessRunStart(Guid.NewGuid(), workstream.Key, workstream.Project, spec.SessionId, submission.Reason,
            limits, submission.StopText)
        {
            Piece = submission.Piece,
            ForWork = submission.ForWork,
            IsHandoffRun = isHandoffRun,
            OverTimeGrace = TimeSpan.FromMinutes(settings.Breakers.OverTimeGraceMinutes),
        };

        Directory.CreateDirectory(_logFolder);
        List<string> folders = new[] { workstream.WorkingDirectory }.Concat(workstream.AddDirectories).ToList();
        BufferedInput input = new BufferedInput(InBackground);
        Active active = new Active(submission, LogOf(start.RunId), Heads(folders), folders,
            new HeadlessRun(start, input, _clock.UtcNow), input, spec.Prompt, spec.Mode);

        ProcessStartRequest request = new ProcessStartRequest(spec.ClaudeExecutablePath, ClaudeArgumentBuilder.Build(spec), spec.WorkingDirectory)
        {
            Environment = spec.Environment,
        };

        return (active, request);
    }

    private void Line(Active active, string line)
    {
        lock (active)
        {
            try
            {
                File.AppendAllText(active.LogPath, line + "\n", Utf8);
            }
            catch (IOException exception)
            {
                TheseusLog.Warning(exception, "Could not keep a line of the headless run's output in {Log}", active.LogPath);
            }

            active.Run.Observe(line);
        }

        Raise();
    }

    private void Exited(Active active, int exitCode)
    {
        DateTimeOffset now = _clock.UtcNow;
        string key = active.Submission.Workstream.Key;
        RunRecord? record = null;
        bool handoff = false;

        // Whatever goes wrong here, the slot is freed and Open in a tab is released: a card left holding a slot would be
        // refused every start until Theseus restarts.
        try
        {
            bool progress = RunProgress.Made(active.HeadsBefore, Heads(active.Folders), active.RecordCalls);

            lock (active)
            {
                record = active.Run.Ended(exitCode, now, progress, active.StartError ?? active.Process?.LastError);
            }

            try
            {
                _ledger.Append(record);
            }
            catch (IOException exception)
            {
                TheseusLog.Error(exception, "Could not record the headless run {Run} of {Workstream} in the ledger", record.RunId, key);
            }

            // Claude Code's own cap ends a run between calls without its handoff, so it is resumed once to write it.
            handoff = active.Run.HitCostCap && !active.Run.Start.IsHandoffRun && !active.OwnerTookOver;

            lock (_gate)
            {
                _active.Remove(key);

                if (!record.IsHandoffRun)
                {
                    _last[key] = record;
                }

                if (handoff)
                {
                    _starting.Add(key);
                }
            }

            TheseusLog.Information(
                "The headless run of {Workstream} ended {Outcome} (exit {Exit}): cost {Cost}, {Tokens} tokens, progress {Progress}{Detail}",
                key, record.Outcome, exitCode, record.CostUsd is { } cost ? Money.Usd(cost) : "not reported", record.Tokens.Counted,
                progress, record.LimitDetail is { } detail ? $", {detail}" : record.Error is { } error ? $", {error}" : string.Empty);

            Ended?.Invoke(record);
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            TheseusLog.Error(exception, "Could not finish recording the headless run of {Workstream}", key);

            lock (_gate)
            {
                _active.Remove(key);
                _starting.Remove(key);
            }

            handoff = false;
        }
        finally
        {
            active.Exited.TrySetResult();
            (active.Process as IDisposable)?.Dispose();
        }

        if (handoff && record is not null)
        {
            Begin(active.Submission, isHandoffRun: true,
                $"Theseus: this run reached its cost limit ({record.LimitDetail?.Replace("Stopped at its limit: ", string.Empty, StringComparison.Ordinal)}). Do no more work. {active.Submission.StopText}");
            Raise();

            return;
        }

        if (!active.OwnerTookOver && record is not null)
        {
            Judge(active.Submission.Workstream, now);
        }

        Release(key);
    }

    private void Judge(Workstream workstream, DateTimeOffset now)
    {
        DateTimeOffset since = workstream.BreakerResetUtc ?? DateTimeOffset.MinValue;
        IEnumerable<RunRecord> runs = _ledger.Read().Where(run => string.Equals(run.Workstream, workstream.Key, StringComparison.OrdinalIgnoreCase) && run.StartedUtc >= since);

        if (BreakerJudge.After(runs, _settings().Breakers, now) is { } trip)
        {
            TheseusLog.Warning("The breaker of {Workstream} tripped: {Detail}", workstream.Key, trip.Detail);
            Tripped?.Invoke(workstream.Key, trip);
        }
    }

    private void Release(string key)
    {
        _queue.Leave(key);
        Pump();
        Raise();
    }

    private void Pump()
    {
        _queue.Cap = _settings().MaxHeadlessRuns;

        while (_queue.TakeNext() is { } next)
        {
            HeadlessSubmission? submission;

            lock (_gate)
            {
                if (_waiting.Remove(next, out submission))
                {
                    _starting.Add(next);
                }
            }

            if (submission is not null)
            {
                InBackground(() => Begin(submission, isHandoffRun: false));
            }
            else
            {
                _queue.Leave(next);
            }
        }
    }

    private void Raise() => Changed?.Invoke();

    private sealed class Active(
        HeadlessSubmission submission,
        string logPath,
        IReadOnlyDictionary<string, string> headsBefore,
        IReadOnlyList<string> folders,
        HeadlessRun run,
        BufferedInput input,
        string prompt,
        LaunchMode mode)
    {
        public HeadlessSubmission Submission { get; } = submission;

        public string LogPath { get; } = logPath;

        public IReadOnlyDictionary<string, string> HeadsBefore { get; } = headsBefore;

        public IReadOnlyList<string> Folders { get; } = folders;

        public HeadlessRun Run { get; } = run;

        public BufferedInput Input { get; } = input;

        public string Prompt { get; } = prompt;

        public LaunchMode Mode { get; } = mode;

        public IHeadlessProcess? Process { get; set; }

        public string? StartError { get; set; }

        public int RecordCalls { get; set; }

        public bool OwnerTookOver { get; set; }

        public TaskCompletionSource Exited { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    // The run is created before its process, so the first line it writes has a run to read it; what the run writes
    // before the process exists is held until it does. A line is written to the process by InBackground, never by the
    // caller: the caller holds the run's lock, and a child slow to read its stdin would hold that lock with it, stalling
    // the tick and the reading of the child's own output, which the child waits on before it reads.
    private sealed class BufferedInput(Action<Action> writeInput) : IHeadlessInput
    {
        private readonly Lock _gate = new();
        private readonly Queue<Action<IHeadlessInput>> _pending = [];
        private IHeadlessInput? _target;
        private bool _writing;

        public void Attach(IHeadlessInput target)
        {
            lock (_gate)
            {
                _target = target;
            }

            WriteHeld();
        }

        public void WriteLine(string line) => Hold(target => target.WriteLine(line));

        public void Close() => Hold(target => target.Close());

        private void Hold(Action<IHeadlessInput> write)
        {
            lock (_gate)
            {
                _pending.Enqueue(write);
            }

            WriteHeld();
        }

        private void WriteHeld()
        {
            lock (_gate)
            {
                if (_target is null || _writing || _pending.Count == 0)
                {
                    return;
                }

                _writing = true;
            }

            writeInput(() =>
            {
                while (true)
                {
                    Action<IHeadlessInput> next;
                    IHeadlessInput target;

                    lock (_gate)
                    {
                        if (_pending.Count == 0)
                        {
                            _writing = false;

                            return;
                        }

                        next = _pending.Dequeue();
                        target = _target!;
                    }

                    next(target);
                }
            });
        }
    }
}
