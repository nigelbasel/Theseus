using System.Diagnostics;
using System.IO;
using Microsoft.Extensions.DependencyInjection;
using Theseus.App.Services;
using Theseus.App.ViewModels;
using Theseus.Model.Abstractions;
using Theseus.Model.Running;
using Theseus.Model.Settings;

namespace Theseus.App.Composition;

/// <summary>
/// Headless runs: the runner, its ledger and logs, the faces it keeps current, and what a run's
/// end, a breaker's trip or a refused queued start tells the board.
/// </summary>
public sealed class RunsModule(StartupState startup)
{
    private static readonly TimeSpan EndWait = TimeSpan.FromSeconds(5);

    /// <summary>Gives the launcher and the shell the headless runner, and ticks it every two seconds.</summary>
    public void Wire(IServiceProvider services)
    {
        if (startup.Launcher is not { } launcher)
        {
            return;
        }

        ShellViewModel shell = services.GetRequiredService<ShellViewModel>();
        SettingsStore settings = services.GetRequiredService<SettingsStore>();
        Theseus.Model.Mcp.McpHandler mcp = services.GetRequiredService<Theseus.Model.Mcp.McpHandler>();

        // The one instance the Time window and the MCP tools read too: a second over the same file lost lines (RUN-18).
        Theseus.Model.Running.RunLedger runLedger = services.GetRequiredService<Theseus.Model.Running.RunLedger>();
        HeadlessStarts starts = new HeadlessStarts((key, why) => shell.StartLost(key, why), shell.CarriedAnswers.Ended, work => startup.Dispatcher.BeginInvoke(work));
        HeadlessRunner runner = new Theseus.Model.Running.HeadlessRunner(
            runLedger,
            settings.Read,
            new SystemClock(),
            (request, line, exited) => Theseus.Model.Running.HeadlessProcess.Start(request, line, exited),
            Path.Combine(startup.DataDirectory, "runs"))
        {
            Tripped = (key, trip) => startup.Dispatcher.BeginInvoke(() => shell.BreakerTripped(key, trip)),
            Refused = starts.Refused,
            NeverBegan = shell.CarriedAnswers.NeverBegan,
            StartOf = new Theseus.Model.Sessions.ProcessProbe().GetStartFileTime,
            EndLeftBehind = EndTree,
            Ended = run =>
            {
                starts.Ended(run);
                startup.Dispatcher.BeginInvoke(shell.RefreshInBackground);
            },
        };

        launcher.Headless = runner;
        _ = shell.BusyLine.Work.Run("Recording runs that were cut short…", runner.RecordRunsCutShort);
        launcher.PieceFor = workstream => shell.CurrentPieceOf(workstream.Key);
        launcher.RunModes = new ObjectiveRunModes(settings, shell.MemberOf, shell.ProjectReadingOf);
        shell.RunLedger = runLedger;
        shell.Headless = runner;
        mcp.ToolCalled = runner.ToolCalled;
        shell.ShowRunOutput = (title, log) => new RunOutputWindow(title, log) { Owner = startup.ActiveWindow }.Show();

        // The dispatcher keeps a running timer alive.
        _ = new System.Windows.Threading.DispatcherTimer(TimeSpan.FromSeconds(2),
            System.Windows.Threading.DispatcherPriority.Background,
            (_, _) =>
            {
                runner.Tick();
                shell.SyncHeadless();
            },
            startup.Dispatcher);
    }

    private static bool EndTree(int processId)
    {
        using Process process = Process.GetProcessById(processId);
        process.Kill(entireProcessTree: true);

        return process.WaitForExit(EndWait);
    }
}
