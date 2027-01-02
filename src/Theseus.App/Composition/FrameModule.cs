using System.IO;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Theseus.App.Markdown;
using Theseus.App.Services;
using Theseus.Infrastructure.Platform.Edge;
using Theseus.App.ViewModels;
using Theseus.Model.Abstractions;
using Theseus.Model.Board;
using Theseus.Model.Diagnostics;
using Theseus.Model.Markdown;
using Theseus.Model.Domain;
using Theseus.Model.Messaging;
using Theseus.Model.Method;
using Theseus.Model.Persistence;
using Theseus.Model.Projects;
using Theseus.Model.Sessions;
using Theseus.Model.Settings;
using Theseus.Model.Setup;

namespace Theseus.App.Composition;

/// <summary>The frame: the start itself, the data snapshot, the settings, the shell, and the main window with its dialogs.</summary>
public sealed class FrameModule(StartupState startup)
{
    private static readonly TimeSpan PluginInstallPatience = TimeSpan.FromMinutes(3);
    private TimeSpan _visibleAfter;

    /// <summary>Registers the frame's objects.</summary>
    public void Register(IServiceCollection services)
    {
        services.AddSingleton<StoreHealth>();
        services.AddSingleton<IDiagramDrawing>(_ => new KeptDiagramDrawing(
            new EdgeDiagramDrawing(Path.Combine(startup.DataDirectory, "diagrams", "page"), new EdgeExecutable().Find, TimeSpan.FromSeconds(90)),
            Path.Combine(startup.DataDirectory, "diagrams", "kept"), DiagramPage.MermaidVersion));
        services.AddSingleton(provider => new DiagramPictures(provider.GetRequiredService<IDiagramDrawing>(), startup.Dispatcher));
        // Checks draw in the style the user's windows show, so what a check draws is kept for the window that opens it.
        services.AddSingleton(provider => new DiagramCheck(provider.GetRequiredService<IDiagramDrawing>(),
            () => startup.Dispatcher.Invoke(() => new DiagramStyleReading().Of(startup.App?.MainWindow))));
        services.AddSingleton<SystemClock>();
        services.AddSingleton(provider =>
        {
            SettingsDocument settings = new(startup.Files.Claim("settings.json"), provider.GetRequiredService<StoreHealth>());
            startup.Files.Defer(settings.Saves);

            return settings;
        });
        services.AddSingleton(provider => new SettingsStore(provider.GetRequiredService<SettingsDocument>()));
        services.AddSingleton(provider => new ShellStores(startup.Folders, startup.Files, new SystemClock(), provider.GetRequiredService<StoreHealth>(),
            provider.GetRequiredService<IProjectReadings>(), provider.GetRequiredService<IProjectFolderEvents>(),
            provider.GetRequiredService<Theseus.Model.Method.MethodInUse>(), provider.GetRequiredService<IToolRunner>()));
        services.AddSingleton(provider =>
        {
            return new ShellViewModel(provider.GetRequiredService<BoardViewModel>(), provider.GetRequiredService<SessionsViewModel>(),
                provider.GetRequiredService<SettingsStore>(), provider.GetRequiredService<LaunchCoordinator>(),
                provider.GetRequiredService<RunLog>(),
                new SessionTodoReader(SessionTodoReader.DefaultDirectory), new TabColourAllocator(),
                new RunEndings(DateTimeOffset.UtcNow),
                startup.Folders, provider.GetRequiredService<ShellStores>(), new SystemClock(),
                new Theseus.App.Platform.Dispatching.WpfUiDispatcher(startup.Dispatcher))
            {
                Steps = startup.Steps,
            };
        });
        services.AddSingleton(provider =>
        {
            ShellViewModel shell = provider.GetRequiredService<ShellViewModel>();

            return new StoreHealthViewModel(provider.GetRequiredService<StoreHealth>(), action => startup.Dispatcher.BeginInvoke(action),
                startup.Confirm, () => startup.Restart(shell), shell.Warn);
        });
    }

    /// <summary>
    /// Before any store opens: a restore asked for in Options. The start-up snapshot is taken in the background once the
    /// board is interactive, so a large data folder never holds up the window.
    /// </summary>
    public void RestoreAndSnapshot()
    {
        DataSnapshots snapshots = new DataSnapshots(startup.DataDirectory);
        startup.Snapshots = snapshots;

        if (snapshots.HasPendingRestore)
        {
            startup.Doing("Restoring a snapshot…");
        }

        startup.Restored = snapshots.ApplyPendingRestore();
        startup.Steps.Mark("restore", StartupState.StartUp);
    }

    /// <summary>Builds the board, the sessions, the launcher and the shell over them, in that order; the board speaks on the shell's notice line.</summary>
    public void BuildShell(IServiceProvider services)
    {
        services.GetRequiredService<BoardViewModel>();
        services.GetRequiredService<SessionsViewModel>();
        services.GetRequiredService<RunLog>();
        services.GetRequiredService<BoardLaunchEventSink>();
        startup.Launcher = services.GetRequiredService<LaunchCoordinator>();
        ShellViewModel shell = services.GetRequiredService<ShellViewModel>();
        shell.Board.Said = shell.Say;
        startup.Steps.Mark("shell built", StartupState.StartUp);
    }

    /// <summary>The stop hook is written only after the owner reads the exact entry and agrees (first-run-setup brief step 1).</summary>
    public void WireFirstRun(IServiceProvider services)
    {
        ShellViewModel shell = services.GetRequiredService<ShellViewModel>();

        shell.FirstRun.ConfirmChange = change =>
            new QuestionWindow("Add the stop hook to Claude Code's settings?", change, "_Add hook entry") { Owner = startup.ActiveWindow }.Ask() == true;
        MethodPluginViewModel methodPlugin = new MethodPluginViewModel(services.GetRequiredService<SettingsStore>(),
            chosen => new PluginInstall(chosen, arguments => services.GetRequiredService<IToolRunner>().Run(ToolsCheck.Claude, arguments, PluginInstallPatience)),
            run => shell.BusyLine.Work.Run("Installing the method plugin…", run))
        {
            IsCarried = chosen => services.GetRequiredService<BuiltInPlugin>().For(chosen) is not null,
            ConfirmInstall = commands => new QuestionWindow("Install the method plugin?",
                $"Theseus will run these Claude Code commands:{Environment.NewLine}{Environment.NewLine}{commands}", "_Install") { Owner = startup.ActiveWindow }.Ask() == true,
        };
        shell.FirstRun.OffThread = check => shell.BusyLine.Work.Run("Looking for the tools Theseus uses…", check);
        shell.FirstRun.MethodPlugin = methodPlugin;
        shell.Settings.MethodPlugin = methodPlugin;
        shell.FirstRun.ShowWindow = () =>
            new FirstRunWindow { Owner = startup.ActiveWindow, DataContext = shell.FirstRun }.ShowDialog();
    }

    /// <summary>Reads the board and the proposals once, before anything is watched.</summary>
    public async Task FirstDraw(IServiceProvider services)
    {
        await services.GetRequiredService<ShellViewModel>().Reconcile.RunInBackground();
        services.GetRequiredService<ProposalsViewModel>().Update();
    }

    public BusyScope Busy(IServiceProvider services, string doing) => services.GetRequiredService<ShellViewModel>().BusyLine.Begin(doing);

    // What is wired after the window is bound raises no change of its own.
    public void ShowWhatWasWired(IServiceProvider services) => services.GetRequiredService<ShellViewModel>().RaiseEverything();

    private void PrepareDraw(IServiceProvider services)
    {
        ShellViewModel shell = services.GetRequiredService<ShellViewModel>();

        startup.Work = shell.BusyLine.Work;
        SavesOffWindow saves = new(startup.Dispatcher.CheckAccess, shell.BusyLine.Work);
        saves.Take(services.GetRequiredService<SettingsDocument>().Saves, "Saving your preferences…");
        services.GetRequiredService<ShellStores>().SaveWith(saves);
        shell.ReadOffThread = (shown, read) => shown.Run(read);
        shell.Board.Filtering.ReadOffThread = (shown, read) => shown.Run(read);
        shell.Board.Filtering.Busy = shell.BusyLine.Begin;
        shell.WorktreeStarts.OffThread = (shown, prepare) => shown.Run(prepare);
        shell.WorktreeStarts.Busy = shell.BusyLine.Begin;
        shell.WorktreeStarts.Changed = shell.ShowStarting;
        startup.WhenInteractive.Add(() => _ = shell.BusyLine.Work.Run("Keeping a copy of the data…", () => startup.Snapshots?.TakeInTime("start-up")));
        shell.CardStarts.Changed = shell.ShowStarting;
        shell.CardStarts.OffThread = (shown, open) => shown.Run(open);
        SettingsStore startSettings = services.GetRequiredService<SettingsStore>();
        Theseus.Model.Launching.StartRecheck recheck = new(startSettings.Read);
        shell.WorktreeStarts.WhyNotNow = asked => shell.Board.Card(asked.Key) is { } card
            ? recheck.WhyNotNow(card.Workstream, card.IsLive)
            : recheck.WhyNotNow(null, false);
        DiagramPictures pictures = services.GetRequiredService<DiagramPictures>();
        pictures.Work = shell.BusyLine.Work;
        startup.App!.Resources[DiagramPictures.ResourceKey] = pictures;
        shell.BusyLine.ShowBusy = () => new Theseus.App.Platform.BusyCursor(System.Windows.Threading.Dispatcher.CurrentDispatcher);
        shell.Reconcile.ShowReading = step => shell.BusyLine.Begin($"Bringing the board up to date: {step}…");
        new Theseus.App.Controls.UnderWay.PressFeedback().Watch();
        shell.ApplyTheme();
    }

    /// <summary>Opens the main window with what its dialogs need. It takes no commands until it is ready.</summary>
    public void ShowWindow(IServiceProvider services)
    {
        PrepareDraw(services);
        Application app = startup.App!;
        ShellViewModel shell = services.GetRequiredService<ShellViewModel>();

        app.MainWindow = new MainWindow { DataContext = shell, IsEnabled = false };
        new Theseus.App.Platform.CommandTimingLog(startup.Information, startup.Warning).Watch(app.MainWindow);
        app.MainWindow.Closing += (_, _) => startup.Files.FlushDeferred();
        ((MainWindow)app.MainWindow).StoreHealthBar.DataContext = services.GetRequiredService<StoreHealthViewModel>();
        // The buttons say what they do (baseline A3, W17): Start only the others only when there are others; Cancel starts nothing.
        shell.ConfirmFlaggedStart = (question, hasOthers) =>
            new QuestionWindow("Start paused or blocked work?", question, "_Clear marks and start",
                hasOthers ? "_Start only the others" : null) { Owner = startup.ActiveWindow }.Ask();
        // Close and Archive ask once, naming what runs and what stops (archive-a-project); Cancel closes nothing (A3).
        shell.ConfirmProjectClose = (caption, question, action) =>
            new QuestionWindow(caption, question, action) { Owner = startup.ActiveWindow }.Ask() == true;
        shell.ConfirmProjectCard = (question, action) =>
            new QuestionWindow($"{action} a card of a running project?", question, $"_{action}") { Owner = startup.ActiveWindow }.Ask() == true;
        // Owned by the active window, or the board when none is: Options closes itself before Project properties opens (W8).
        shell.AskProjectProperties = properties =>
            new ProjectPropertiesWindow(properties) { Owner = startup.ActiveWindow }.ShowDialog() == true;
        // Owned by the window it was asked from, so a spec window is blocked behind its question.
        shell.ConfirmAcceptSpec = (spec, question) => new AcceptSpecQuestion(shell, () => startup.ActiveWindow).Ask(spec, question);
        // Stays modal: a refusal only in the status line read as "nothing happens".
        shell.ExplainRefusal = (title, text) =>
        {
            QuestionWindow box = QuestionWindow.Information(title, text);
            box.Owner = startup.ActiveWindow;
            box.ShowDialog();
        };
        // A start a breaker refused offers the reset where Start was pressed; Cancel starts nothing.
        shell.AskRefusedStart = (title, text, action) =>
            new QuestionWindow(title, text, action) { Owner = startup.ActiveWindow }.Ask() == true;
        // Decide later is Cancel, so Esc chooses it; "(Esc)" is not part of its label (A3).
        shell.AskStartRequest = (title, question) =>
            new QuestionWindow(title, question, "_Allow and start", "_Refuse", "Decide later") { Owner = startup.ActiveWindow }.Ask();
        shell.StartRequests.Changed += (_, _) => startup.Dispatcher.BeginInvoke(shell.RefreshInBackground);
        shell.AskNewProject = (name, title, row) =>
        {
            NewProjectWindow window = new NewProjectWindow(name, title, row) { Owner = startup.MainWindow };

            return window.ShowDialog() == true ? window.Details : null;
        };
        // A question asked with ask_owner is answered here (2.4e); Cancel answers nothing.
        shell.AskAnswer = model => new AnswerQuestionWindow(model) { Owner = startup.ActiveWindow }.ShowDialog() == true ? model : null;
        shell.AskText = (title, label, initial) =>
        {
            return new TextPromptWindow(title, label, initial) { Owner = startup.ActiveWindow }.Ask();
        };
        shell.Records = new RecordsOpening(shell.Unwatched, shell.OpenFile, model => new RecordsWindow(model) { Owner = startup.MainWindow }.Show());
        shell.ShowProposalWindow = model => new ProposalWindow(model) { Owner = startup.MainWindow }.Show();
        Dictionary<string, SpecWindow> specWindows = new Dictionary<string, SpecWindow>(StringComparer.OrdinalIgnoreCase);
        shell.ShowSpec = model =>
        {
            string key = $"{model.Shown.Project}/{model.Shown.Slug}";

            if (specWindows.TryGetValue(key, out SpecWindow? open))
            {
                open.Activate();

                return;
            }

            SpecWindow window = new SpecWindow(model, shell.SettingsStore.Read().SpecWindow,
                placement => shell.SettingsStore.Write(shell.SettingsStore.Read() with { SpecWindow = placement }))
            {
                Owner = startup.MainWindow,
            };
            window.Closed += (_, _) => specWindows.Remove(key);
            specWindows[key] = window;
            window.Show();
        };
        shell.PlanAsks = new PlanAsks(() =>
        {
            AddObjectiveWindow window = new AddObjectiveWindow { Owner = startup.MainWindow };

            return window.ShowDialog() == true ? window.Objective : null;
        }, (title, label, items) => new ChoiceWindow(title, label, items) { Owner = startup.ActiveWindow }.Ask())
        {
            Reason = asked => new ReasonWindow(asked) { Owner = startup.ActiveWindow }.Ask(),
        };
        shell.AskAddToProject = (projects, slug, chosen) =>
        {
            AddToProjectWindow window = new AddToProjectWindow(projects, slug, chosen) { Owner = startup.MainWindow };

            return window.ShowDialog() == true ? window.Choice : null;
        };
        TimeFirstRender();
        app.MainWindow.Show();
        startup.Steps.Mark("window shown", StartupState.StartUp);
    }

    public void Ready(IServiceProvider services)
    {
        ShellViewModel shell = services.GetRequiredService<ShellViewModel>();
        Window window = startup.MainWindow!;

        window.IsEnabled = true;

        if (window.IsActive)
        {
            window.Focus();
        }

        startup.Dispatcher.BeginInvoke(Interactive, System.Windows.Threading.DispatcherPriority.ApplicationIdle);

        // A board with no projects folder is set up before anything is greyed out; once the board is drawn.
        if (Theseus.Model.Setup.FirstRunSetup.ShowsAtStartup(services.GetRequiredService<SettingsStore>().Read()))
        {
            startup.Dispatcher.BeginInvoke(shell.FirstRun.Open, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }
    }

    private void TimeFirstRender()
    {
        Window window = startup.MainWindow!;

        window.ContentRendered += Rendered;

        void Rendered(object? sender, EventArgs args)
        {
            window.ContentRendered -= Rendered;
            _visibleAfter = SinceProcessStart();
            startup.Steps.Mark("window drawn", StartupState.StartUp);
            startup.Drawn();
        }
    }

    private static TimeSpan SinceProcessStart() => DateTime.Now - System.Diagnostics.Process.GetCurrentProcess().StartTime;

    private void Interactive()
    {
        startup.Steps.Mark("interactive", StartupState.StartUp);
        startup.Steps.End(StartupState.StartUp);
        startup.Information("Cold start: the window was visible {Visible:0} ms and the board interactive {Interactive:0} ms after the process started",
            _visibleAfter.TotalMilliseconds, SinceProcessStart().TotalMilliseconds);

        TimeSpan interval = TimeSpan.FromMilliseconds(100);
        UiLagHeartbeat heartbeat = new(TimeProvider.System, startup.Steps, startup.StepLog, interval, TimeSpan.FromMilliseconds(100));
        startup.Heartbeat = heartbeat;
        // At input's priority a tick waits as long as a click would; at a higher one it slips in between queued work
        // and under-reads a freeze.
        startup.HeartbeatTimer = new System.Windows.Threading.DispatcherTimer(interval, System.Windows.Threading.DispatcherPriority.Input,
            (_, _) => heartbeat.Tick(), startup.Dispatcher);
        Microsoft.Win32.SystemEvents.PowerModeChanged += startup.PowerModeChanged;

        foreach (Action work in startup.WhenInteractive)
        {
            work();
        }
    }
}
