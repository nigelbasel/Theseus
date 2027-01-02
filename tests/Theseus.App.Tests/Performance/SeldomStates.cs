using System.Windows.Threading;
using Theseus.App.Services;
using Theseus.App.ViewModels;
using Theseus.Model.Attention;
using Theseus.Model.Domain;
using Theseus.Model.Launching;
using Theseus.Model.Layout;
using Theseus.Model.Persistence;
using Theseus.Model.Projects;
using Theseus.Model.Reporting.Time;
using Theseus.Model.Running;
using Theseus.Model.Stopping;
using Theseus.Model.Setup;
using Theseus.Model.Usage;

namespace Theseus.Tests.Performance;

/// <summary>The states a user meets seldom: a headless run, a session that would not close or was lost, a project that does not read, and the options.</summary>
internal sealed class SeldomStates(StagedShell staged, WorkstreamCardViewModel quiet)
{
    /// <summary>Every state, by name.</summary>
    public static IReadOnlyDictionary<string, Func<SeldomStates, object>> All { get; } = new Dictionary<string, Func<SeldomStates, object>>(StringComparer.Ordinal)
    {
        ["a card running headless"] = states => states.RunningHeadless(),
        ["a session that would not close"] = states => states.WouldNotClose(),
        ["a session lost"] = states => states.SessionLost(),
        ["a handover to rename"] = states => states.HandoffToRename(),
        ["a card with scenarios"] = states => states.WithScenarios(),
        ["a project that does not read"] = states => states.ProjectUnread(),
        ["a project closed"] = states => states.ProjectClosed(),
        ["an objective chosen"] = states => states.ObjectiveChosen(),
        ["windows to arrange"] = states => states.WindowsToArrange(),
        ["windows arranged"] = states => states.WindowsArranged(),
        ["every option set up"] = states => states.EveryOption(),
        ["time recorded"] = states => states.TimeRecorded(),
        ["a folder trusted"] = states => states.FolderTrusted(),
    };

    private ShellViewModel Shell => staged.Shell;

    private string Data => staged.Fixture.Folders.Data;

    private DateTimeOffset Now => staged.Fixture.Clock.UtcNow;

    private object RunningHeadless()
    {
        HeadlessRunner runner = new(new RunLedger(Path.Combine(Data, "headless-ledger.jsonl")), staged.Fixture.Settings.Read, staged.Fixture.Clock,
            (_, _, exited) => new ObedientChild(exited), Path.Combine(Data, "headless-runs"))
        {
            InBackground = work => work(),
        };

        return After(() =>
        {
            staged.Fixture.Launcher.Headless = runner;
            Shell.Headless = runner;
            runner.Submit(new HeadlessSubmission(quiet.Workstream,
                new LaunchSpec(Guid.NewGuid().ToString(), LaunchMode.FirstRun, "claude.exe", quiet.Workstream.WorkingDirectory, quiet.Title, "Read your brief.", []),
                RunReason.Owner, "Write your handoff and stop."));
            TickOnly(quiet);
            Shell.Refresh();
        });
    }

    // Asked to stop and handed over; its tab cannot be found to type /exit into.
    private object WouldNotClose()
    {
        string session = Guid.NewGuid().ToString();
        string handoff = Path.Combine(Data, "handoff.md");
        staged.Fixture.InstallHook();
        staged.Fixture.Live(session, "idle", Now.AddMinutes(-30));
        staged.Fixture.Stores.StopRequests.Write(new PendingStopRequest(session, quiet.Key, quiet.Title, "Stop.", Now.AddMinutes(-20), Now.AddHours(12)) { HandoffPath = handoff });
        staged.Fixture.Stores.StopRequests.Claim(session, Now.AddMinutes(-19));
        File.WriteAllText(handoff, "# Handover\n");
        File.SetLastWriteTimeUtc(handoff, Now.AddMinutes(-10).UtcDateTime);

        After(() =>
        {
            quiet.Workstream = quiet.Workstream with { LastSessionId = session };
            Shell.Board.Persist(quiet);
            TickOnly(quiet);
            Shell.Refresh();
        });

        // The first refresh tries to close it, and the next shows what came of it.
        return After(Shell.Refresh);
    }

    private object SessionLost()
    {
        staged.Fixture.Live(Guid.NewGuid().ToString(), "idle", Now.AddMinutes(-5), quiet.Title);

        return After(Shell.Refresh);
    }

    private object HandoffToRename() => After(() =>
    {
        TickOnly(quiet);
        quiet.HandoffRenameTo = Path.Combine(Data, "HANDOFF-renamed.md");
    });

    // In a folder chosen for a project, as a card in none would use this machine's own; its card is chosen in the project's view.
    private object WithScenarios()
    {
        ProjectCardViewModel project = Shell.Board.ProjectCards.First();
        After(() => project.OpenCommand!.Execute(null));
        PieceNodeViewModel piece = Shell.ProjectView!.AllNodes.First(node => node.Piece.Card is { IsArchived: false });
        string scenarios = Path.Combine(staged.Fixture.Folders.Holdouts, "chosen");
        Directory.CreateDirectory(Path.Combine(scenarios, "scenarios"));
        File.WriteAllText(Path.Combine(scenarios, "scenarios", "one.md"), $"Checks: {piece.Piece.CardKey}");
        staged.Fixture.Settings.Settings = staged.Fixture.Settings.Settings with
        {
            ProjectHoldoutFolders = new Dictionary<string, string> { [project.Name] = scenarios },
        };
        After(Shell.Refresh);

        return After(() => Shell.ProjectView!.Select(Shell.ProjectView.AllNodes.First(node => node.Piece.CardKey == piece.Piece.CardKey)));
    }

    private object ProjectUnread()
    {
        string project = Shell.Board.ProjectCards.Last().Name;
        File.WriteAllText(Path.Combine(staged.Fixture.Settings.Settings.ProjectsFolder, project, "project.md"), "Not a project.\n");
        After(Shell.Refresh);
        staged.SettleUntil(() => Shell.Board.ProjectCards.Any(card => card.Name == project && card.IsDimmed), $"{project} as one that does not read");

        return Shell;
    }

    private object ProjectClosed()
    {
        ProjectCardViewModel project = Shell.Board.ProjectCards.First();
        Shell.ConfirmProjectClose = (_, _, _) => true;

        return After(() =>
        {
            project.CloseCommand!.Execute(null);
            Shell.Refresh();
        });
    }

    private object ObjectiveChosen()
    {
        After(() => Shell.Board.ProjectCards.First().OpenCommand!.Execute(null));

        return After(() => Shell.ProjectView!.Select(Shell.ProjectView.Phases[0].Objectives[0]));
    }

    private object WindowsToArrange()
    {
        staged.Fixture.Terminals.Add(new TerminalWindow(0, new LayoutRect(0, 0, 800, 600), IsMinimised: false, ["A tab"]));

        return After(() => Shell.Arrange.OpenCommand.Execute(null));
    }

    // The window has no handle, so nothing on the desktop moves.
    private object WindowsArranged()
    {
        WindowsToArrange();

        return After(() => Shell.Arrange.ApplyCommand.Execute(null));
    }

    private object EveryOption()
    {
        Shell.Settings.Snapshots = new SnapshotsViewModel(new DataSnapshots(Data), (_, _, _) => true, () => { }, Shell.InBackground, Shell.Warn);
        new DataSnapshots(Data).Take("start-up");
        Shell.Usage = new UsageViewModel(new NoUsage(), new UsagePollSchedule(staged.Fixture.Clock), staged.Fixture.Clock);
        Shell.Settings.MethodPlugin = new MethodPluginViewModel(staged.Fixture.Settings, chosen => new PluginInstall(chosen, _ => new ToolRun(true, string.Empty)), run => Task.Run(run))
        {
            ConfirmInstall = _ => true,
        };

        staged.Fixture.Clock.UtcNow = Now + UsagePollSchedule.MinimumInterval;
        GuardViewModel guard = Shell.Settings.Guards[0];
        Directory.CreateDirectory(Path.GetDirectoryName(guard.GuardPath)!);
        File.WriteAllText(guard.GuardPath, "// The guard installed.");
        File.WriteAllText(guard.GuardPath + ".previous", "// The copy it replaced.");

        return After(() =>
        {
            Shell.Settings.OpenCommand.Execute(null);
            Shell.Settings.Snapshots.Load();
        });
    }

    private object FolderTrusted()
    {
        // Without Claude Code's file there is nothing to rewrite, and the press would be measured doing nothing.
        File.WriteAllText(staged.Fixture.Folders.ClaudeConfigFile, "{}");

        return After(() => Shell.Settings.FolderTrust!.ResetCommand.Execute(null));
    }

    private object TimeRecorded()
    {
        DateTimeOffset start = Now.AddDays(-1);
        TimeFact[] facts = [.. Enumerable.Range(0, 200).Select(index => new TimeFact(index % 2 == 0 ? AttentionKind.Attended : AttentionKind.Machine, start.AddMinutes(index),
            start.AddMinutes(index + 1), DateOnly.FromDateTime(start.LocalDateTime), quiet.Key, quiet.Title, "project-1", "ABC-1"))];
        After(() =>
        {
            Shell.Time.Records = _ => new TimeData(facts, [], [], [], []);
            Shell.Time.OpenCommand.Execute(null);
            Shell.Time.RangeKind = Shell.Time.RangeKinds.Single(range => range.Value == TimeRangeKind.Yesterday);
        });
        Pump(() => Shell.Time.Rows.Any(row => row.IsTickable));

        return After(() =>
        {
            Shell.Time.Rows.First(row => row.IsTickable).IsTicked = true;
            Shell.Time.ShowIntervalsCommand.Execute(null);
            Shell.Time.Rows.First(row => row.IsTickable).IsTicked = true;
        });
    }

    // What waits on WPF's own dispatcher runs only when it is asked to.
    private void Pump(Func<bool> until)
    {
        for (int tries = 0; tries < 100 && !until(); tries++)
        {
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Background);
            staged.Window.Settle(TimeSpan.FromMilliseconds(50));
        }
    }

    private void TickOnly(WorkstreamCardViewModel ticked)
    {
        foreach (WorkstreamCardViewModel card in Shell.Board.Cards)
        {
            card.IsSelected = card == ticked;
        }
    }

    private object After(Action step)
    {
        staged.Window.Run(step);
        staged.Settle();

        return Shell;
    }

    private sealed class NoUsage : IUsageClient
    {
        public Task<UsageFetchResult> FetchAsync(CancellationToken cancellationToken) => Task.FromResult(UsageFetchResult.Ok(AccountUsage.None));
    }
}
