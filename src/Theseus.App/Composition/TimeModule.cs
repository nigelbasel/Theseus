using System.IO;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using Theseus.App.Services;
using Theseus.App.ViewModels;
using Theseus.Model.Attention;
using Theseus.Model.Diagnostics;
using Theseus.Model.Domain;
using Theseus.Model.Links;
using Theseus.Model.Locks;
using Theseus.Model.Persistence;
using Theseus.Model.Sessions;

namespace Theseus.App.Composition;

/// <summary>
/// Time: the sampled attention, the work log sessions write through start_work, the ledger of headless runs, the
/// sampler that stamps each line with its piece, and the Time window that reads them all.
/// </summary>
public sealed class TimeModule(StartupState startup, ProjectsModule projects)
{
    private IReadOnlyList<MethodBreak> _breaks = [];

    /// <summary>Registers time's objects.</summary>
    public void Register(IServiceCollection services)
    {
        services.AddSingleton(provider => new Theseus.Model.Attention.AttentionLog(
            startup.Files.Claim("attention.jsonl")));
        services.AddSingleton(provider => new Theseus.Model.Attention.WorkLog(
            startup.Files.Claim("work.jsonl")));
        services.AddSingleton(provider => new Theseus.Model.Running.RunLedger(
            startup.Files.Claim("run-ledger.jsonl")));
        services.AddSingleton(provider => new JsonLinesLog<Theseus.Model.Attention.AttentionGap>(
            startup.Files.Claim("attention-gaps.jsonl")));
        services.AddSingleton(provider => new JsonLinesLog<Theseus.Model.Attention.MethodBreak>(
            startup.Files.Claim("attention-methods.jsonl")));
    }

    public void ReadStores(IServiceProvider services)
    {
        services.GetRequiredService<Theseus.Model.Running.RunLedger>();
        _breaks = MethodBreaks.Ensure(services.GetRequiredService<JsonLinesLog<MethodBreak>>(), DateTimeOffset.UtcNow);
    }

    /// <summary>Machine time as reported: the sampled intervals with the ledger's headless runs merged in, overlaps removed (7.3).</summary>
    public IReadOnlyList<Theseus.Model.Attention.AttentionInterval> Measured(IServiceProvider services) =>
        Theseus.Model.Reporting.Time.MachineTime.Merge(services.GetRequiredService<Theseus.Model.Attention.AttentionLog>().Read(),
            services.GetRequiredService<Theseus.Model.Running.RunLedger>().Read());

    /// <summary>Gives the stand-up the links and the work log.</summary>
    public void WireStandup(IServiceProvider services)
    {
        ShellViewModel shell = services.GetRequiredService<ShellViewModel>();
        shell.UseStandupRecords(services.GetRequiredService<LinkBook>(), services.GetRequiredService<Theseus.Model.Attention.WorkLog>());
        shell.Standup.Work = shell.BusyLine.Work;
    }

    /// <summary>
    /// 7.3, all time recorded against the piece it was spent on: the sampler, now seeing Theseus's own windows and every
    /// busy session, stamping each line and checkpointing what is open; the dated method break; lock waits taken out of
    /// machine time; and starts nobody stopped, stopped once their card has been idle for eight hours.
    /// </summary>
    public void WireRecording(IServiceProvider services)
    {
        ShellViewModel shell = services.GetRequiredService<ShellViewModel>();
        RunLog runs = services.GetRequiredService<RunLog>();
        Theseus.Model.Attention.AttentionLog attention = services.GetRequiredService<Theseus.Model.Attention.AttentionLog>();
        Theseus.Model.Projects.StageReportBook stageReports = services.GetRequiredService<Theseus.Model.Projects.StageReportBook>();
        Theseus.Model.Projects.PieceEvents pieceEvents = services.GetRequiredService<Theseus.Model.Projects.PieceEvents>();
        Theseus.Model.Mcp.McpHandler mcp = services.GetRequiredService<Theseus.Model.Mcp.McpHandler>();
        Theseus.Model.Attention.WorkLog workLog = services.GetRequiredService<Theseus.Model.Attention.WorkLog>();
        LockHistory lockHistory = services.GetRequiredService<LockHistory>();

        mcp.MethodBreaksRecorded = () => _breaks;
        mcp.LockWaits = () => Theseus.Model.Attention.LockWaits.From(lockHistory.Read(), [.. (shell.Snapshots?.Current.Cards ?? []).Select(card => card.Workstream)]);

        Theseus.Model.Attention.AttentionStamp StampOf(Workstream card) =>
            new(card.Project ?? shell.MemberOf(card.Key)?.Project, projects.PieceOf(services, card.Key),
                stageReports.NowAtOf(card.Key)?.Stage?.ToString());

        AttentionSampler sampler = new(
            () => [.. shell.Board.Cards.Select(card => card.Workstream)],
            new SessionRegistryReader(SessionRegistryReader.DefaultDirectory, new ProcessProbe()),
            attention,
            new Theseus.Model.Attention.AttentionCheckpoint(startup.Files.Claim("attention-open.json")),
            services.GetRequiredService<JsonLinesLog<Theseus.Model.Attention.AttentionGap>>(),
            Theseus.Model.Attention.SessionCards.Over(runs.FilePath, runs.Read),
            handle => AttentionSampler.FocusOf(handle, shell.AttentionFocus),
            StampOf);
        startup.Attention = sampler;
        sampler.Sampled += cards => pieceEvents.Watch([.. cards, .. shell.Board.ArchivedWorkstreams]);
        sampler.Start();

        startup.StaleStarts = shell.BusyLine.Work.Every("Looking for work nobody stopped…", TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(10), () =>
        {
            try
            {
                IReadOnlyList<WorkMark> due = Theseus.Model.Attention.StaleStarts.Due(workLog.Read(), Measured(services), DateTimeOffset.UtcNow);

                foreach (WorkMark stop in due)
                {
                    workLog.Append(stop);
                    startup.Information("Stopped {Card}'s start of work, idle since {Since} ({Summary})", stop.Workstream, stop.At,
                        stop.Summary);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                startup.Warning(exception, "The check for starts nobody stopped could not run");
            }
        });
    }

    /// <summary>7.4: the Time window reads every time record, read only, on each refresh. Nothing is written back.</summary>
    public void WireTimeWindow(IServiceProvider services)
    {
        ShellViewModel shell = services.GetRequiredService<ShellViewModel>();
        RunLog runs = services.GetRequiredService<RunLog>();
        Theseus.Model.Attention.WorkLog workLog = services.GetRequiredService<Theseus.Model.Attention.WorkLog>();
        LockHistory lockHistory = services.GetRequiredService<LockHistory>();
        Theseus.Model.Running.RunLedger ledger = services.GetRequiredService<Theseus.Model.Running.RunLedger>();
        JsonLinesLog<Theseus.Model.Attention.AttentionGap> gaps = services.GetRequiredService<JsonLinesLog<Theseus.Model.Attention.AttentionGap>>();
        JsonLinesLog<Theseus.Model.Attention.MethodBreak> methods = services.GetRequiredService<JsonLinesLog<Theseus.Model.Attention.MethodBreak>>();

        BoardSnapshotSource board = services.GetRequiredService<BoardSnapshotSource>();

        IReadOnlyList<Workstream> Cards() => [.. board.Current.Cards.Select(card => card.Workstream)];

        IReadOnlyList<Theseus.Model.Reporting.Time.TimeFact> Facts(IReadOnlyList<Workstream> cards, DateTimeOffset now) =>
            Theseus.Model.Reporting.Time.TimeFactBuilder.Build(
                Measured(services), workLog.Read(), Theseus.Model.Attention.LockWaits.From(lockHistory.Read(), cards), cards, shell.MemberOf,
                TimeZoneInfo.Local, now);

        shell.Time.Records = range =>
        {
            IReadOnlyList<Workstream> cards = Cards();
            DateTimeOffset now = DateTimeOffset.Now;

            return new Theseus.Model.Reporting.Time.TimeData(
                Facts(cards, now),
                Theseus.Model.Reporting.Time.RunFactBuilder.Build(ledger.Read(), cards, TimeZoneInfo.Local),
                Theseus.Model.Reporting.Time.OpenTimeBuilder.For(range.First, range.Last, runs.Read(), cards,
                    sessionId => shell.Sessions.Snapshot.WithSessionId(sessionId).Count > 0, now),
                gaps.Read(),
                methods.Read());
        };
        shell.Figures.AddUp = () => new Theseus.Model.Reporting.Time.TimeTotals(
            new Theseus.Model.Reporting.Time.TimeData(Facts(Cards(), DateTimeOffset.Now), [], [], [], methods.Read()), shell.PieceIds.Pieces);
        shell.Figures.OffThread = read => shell.BusyLine.Work.Run("Adding up the time…", read);
        shell.Time.OffThread = read => shell.BusyLine.Work.Run("Working out the time report…", read);
        shell.Figures.Changed += (_, _) =>
        {
            shell.Figures.Show(shell.Board);
            shell.ProjectView?.ShowTimes();

            foreach (KanbanRowViewModel row in shell.AllProjectsView?.Rows ?? [])
            {
                row.Source.View?.ShowTimes();
            }
        };

        DispatcherTimer timer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(5) };
        timer.Tick += async (_, _) =>
        {
            timer.Interval = TimeSpan.FromMinutes(1);

            if (startup.Resources?.UnderPressure == true)
            {
                return;
            }

            try
            {
                await shell.Figures.ReadAsync();
            }
            catch (Exception exception)
            {
                // A timer's async handler that throws ends the app; the figures wait for the next minute instead.
                startup.Warning(exception, "The recorded time could not be added up for the cards");
            }
        };
        timer.Start();
    }
}
