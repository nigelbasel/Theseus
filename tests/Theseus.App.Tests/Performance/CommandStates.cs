using Theseus.App.ViewModels;
using Theseus.Model.Domain;
using Theseus.Model.Running;
using Theseus.Model.Duties;
using Theseus.Model.Links;
using Theseus.Model.Reporting.Time;
using Theseus.Model.Stopping;

namespace Theseus.Tests.Performance;

/// <summary>
/// The states a command is pressed in, by the name CommandBudget.txt gives them. Each is reached as a user reaches it, and
/// gives what its commands are found from: the shell, or the window it opened.
/// </summary>
internal sealed class CommandStates(StagedShell staged)
{
    /// <summary>Every state, by name.</summary>
    public static IReadOnlyDictionary<string, Func<CommandStates, object>> All { get; } = new Dictionary<string, Func<CommandStates, object>>(
        [
            .. PanelStates.All.Select(state => KeyValuePair.Create(state.Key, (CommandStates states) => state.Value(states.Panels))),
            .. SeldomStates.All.Select(state => KeyValuePair.Create(state.Key, (CommandStates states) => state.Value(states.Seldom))),
            .. ProjectStates.All.Select(state => KeyValuePair.Create(state.Key, (CommandStates states) => state.Value(states.Projects))),
        ], StringComparer.Ordinal)
    {
        ["board"] = states => states.TwoTicked(),
        ["project"] = states => states.InAProject(),
        ["one card ticked"] = states => states.OneTicked(_ => { }),
        ["a paused card ticked"] = states => states.OneTicked(card => card.Workstream = card.Workstream.Pause()),
        ["a card stopped after failing runs"] = states => states.OneTicked(card =>
            card.Workstream = card.Workstream with { Breaker = new BreakerTrip(BreakerKind.NoProgress, "Three runs without progress.", DateTimeOffset.UtcNow) }),
        ["a card that can resume"] = states => states.CanResume(),
        ["a card with a tag"] = states => states.Tagged(),
        ["a card running"] = states => states.Running(),
        ["a card running in a project"] = states => states.RunningInAProject(),
        ["a card held for its inputs"] = states => states.HeldForInputs(),
        ["a card with a link"] = states => states.Linked(),
        ["stops left by an earlier run"] = states => states.StopsLeft(),
        ["cards folded"] = states => states.After(() => states.Shell.CollapseInactiveCommand.Execute(null)),
        ["the grid folded"] = states => states.GridFolded(),
        ["the archive showing"] = states => states.ArchiveShowing(),
        ["a search typed"] = states => states.Searching(states.Quiet.Title),
        ["a match found"] = states => states.MatchFound(),
        ["a search only the archive matches"] = states => states.Searching(states.Shell.Board.ArchivedWorkstreams[0].Title),
        ["a piece chosen in a project"] = states => states.PieceChosen(),
        ["a card with worktrees"] = states => states.WithWorktrees(),
        ["a step back in a project"] = states => states.SteppedBack(),
        ["all projects open"] = states => states.After(() => states.Shell.OpenAllProjectsCommand.Execute(null)),
        ["a new workstream filled in"] = states => states.NewWorkstreamFilledIn(),
        ["properties being changed"] = states => states.PropertiesChanged(),
        ["settings typed in"] = states => states.SettingsTypedIn(),
        ["the first run's second step"] = states => states.SecondStep(),
        ["yesterday's reports"] = states => states.YesterdaysReports(),
        ["a duty paused"] = states => states.DutyPaused(),
        ["the duties window"] = states => states.Duties(),
        ["duties on the board"] = states => states.DutiesOnTheBoard(),
    };

    private const string LeftStopping = "11111111-2222-3333-4444-555555555555";

    private ShellViewModel Shell => staged.Shell;

    private PanelStates Panels => new(staged, Quiet);

    private SeldomStates Seldom => new(staged, Quiet);

    private ProjectStates Projects => new(staged, Panels);

    // One on the board itself: a card inside a project's tile is not among those the board's commands act on.
    private WorkstreamCardViewModel Quiet => Shell.Board.ShownCards.First(card => !card.IsLive && !card.IsPaused);

    /// <summary>A shell over the board, reading in the background as the app does.</summary>
    public static StagedShell Stage(DataFolderPaths paths)
    {
        StagedShell staged = new(paths, LeftStopping);
        ShellViewModel shell = staged.Shell;
        BackgroundWork background = new();
        staged.Background = background;
        shell.ReadOffThread = background.Run;
        shell.Board.Filtering.ReadOffThread = background.Run;
        shell.CardStarts.OffThread = background.Run;
        shell.WorktreeStarts.OffThread = background.Run;
        new PressAnswers(staged).Give();
        staged.Fixture.Launcher.RunModes = new ObjectiveRunModes(staged.Fixture.Settings, shell.MemberOf, shell.ProjectReadingOf);

        return staged;
    }

    // The board as it is put back before each press: no project open, two cards ticked and one in the drawer.
    public object TwoTicked()
    {
        staged.Window.Run(() =>
        {
            if (Shell.IsProjectOpen)
            {
                Shell.CloseProjectCommand.Execute(null);
            }

            Shell.Board.ShowArchived = false;

            foreach (WorkstreamCardViewModel card in Shell.Board.Cards)
            {
                card.IsSelected = false;
            }

            foreach (WorkstreamCardViewModel card in Shell.Board.ShownCards.Take(2))
            {
                card.IsSelected = true;
            }

            Shell.SelectCardCommand.Execute(Shell.Board.ShownCards[0]);
        });

        return Shell;
    }

    private object InAProject() => After(() => Shell.Board.ProjectCards.First().OpenCommand!.Execute(null));

    private object OneTicked(Action<WorkstreamCardViewModel> with) => After(() =>
    {
        WorkstreamCardViewModel ticked = Quiet;
        TickOnly(ticked);
        with(ticked);
    });

    // Said once the board is settled: reading its transcripts would take it back.
    private object CanResume()
    {
        object root = OneTicked(_ => { });
        WorkstreamCardViewModel ticked = Shell.Board.ShownCards.First(card => card.IsSelected);
        staged.Window.Run(() => ticked.CanResume = true);

        return root;
    }

    private object Running()
    {
        WorkstreamCardViewModel card = Quiet;
        Start(card);

        return After(() => TickOnly(card));
    }

    private object HeldForInputs()
    {
        WorkstreamCardViewModel card = Quiet;
        staged.Links!.Add(LinkKind.HandsOver, Shell.Board.ShownCards.First(each => each != card).Key, card.Key);
        After(Shell.Refresh);

        return After(() => Shell.StartCardCommand.Execute(card));
    }

    private object Linked()
    {
        WorkstreamCardViewModel card = Quiet;
        string other = Shell.Board.ShownCards.First(each => each != card).Key;
        staged.Links!.Add(LinkKind.HandsOver, card.Key, other);
        staged.Links.Add(LinkKind.ReportsBack, other, card.Key, Path.Combine(staged.Fixture.Folders.Data, "REPORT.md"));
        After(Shell.Refresh);

        return After(() => Shell.SelectCardCommand.Execute(card));
    }

    private object StopsLeft()
    {
        WorkstreamCardViewModel card = Quiet;
        staged.Fixture.AskedToStop(LeftStopping, card.Key);
        Start(card, LeftStopping);

        return After(() => TickOnly(card));
    }

    private object RunningInAProject()
    {
        string project = Shell.Board.ProjectCards.First().Name;
        Start(Shell.Board.Cards.First(card => !card.Workstream.IsArchived && card.Workstream.Project == project));

        return InAProject();
    }

    private void Start(WorkstreamCardViewModel card) => Start(card, Guid.NewGuid().ToString());

    private void Start(WorkstreamCardViewModel card, string session) => After(() =>
    {
        card.Workstream = card.Workstream with { LastSessionId = session };
        Shell.Board.Persist(card);
        staged.Fixture.InstallHook();
        staged.Fixture.Live(session, "waiting", staged.Fixture.Clock.UtcNow.AddMinutes(-5));
        Shell.Refresh();
    });

    private object GridFolded() => After(() =>
    {
        Shell.Board.StageHeaders[0].IsCollapsed = true;
        Shell.Board.StageHeaders[1].Weight = 2;
    });

    private object ArchiveShowing()
    {
        After(() => Shell.Board.ShowArchived = true);

        return After(() => TickOnly(Shell.Board.ShownCards[0]));
    }

    private object Searching(string text) => After(() => Shell.Board.Search.Text = text);

    private object MatchFound()
    {
        Searching(Quiet.Title);

        return After(() => Shell.NextMatchCommand.Execute(null));
    }

    private object Duties()
    {
        DutyBook book = new(new DutyStore(Path.Combine(staged.Fixture.Folders.Data, "duties.json")), staged.Fixture.Clock, TimeZoneInfo.Utc);
        book.Set(Quiet.Key, "Check in", "Say how it went.", DutyCadence.Every(TimeSpan.FromMinutes(5)), DutyEnd.Never, null);
        book.Set(Quiet.Key, "Tidy up", "Tidy the notes.", DutyCadence.Every(TimeSpan.FromHours(5)), DutyEnd.Never, null);
        staged.OffWindow.Take(book.Saves, "Saving the duties…");
        DutiesViewModel? opened = null;
        After(() =>
        {
            Shell.Duties = book;
            Shell.ShowDutiesWindow = window => opened = window;
            Shell.AskDuty = _ => true;
            Shell.ConfirmDutyDelete = _ => true;
            Shell.OpenDutiesCommand.Execute(null);
            opened!.Rows[0].IsTicked = true;
        });

        return opened!;
    }

    private object Tagged() => After(() =>
    {
        WorkstreamCardViewModel card = Quiet;
        TickOnly(card);
        Shell.Board.Tags.Set([card], "gateway", on: true);
        Shell.Board.Search.FilterByTagCommand.Execute("gateway");
        Shell.SelectCardCommand.Execute(card);
        Shell.Drawer.TagEditor.NewTag = "another";
        card.TagMenu = Shell.Board.Tags.MenuFor(card);
        card.SetItems([new CardItemRow("ABC-7", "An issue", "https://example.com/ABC-7") { Open = staged.Fixture.Desktop.Open }], []);
        Shell.Settings.OpenCommand.Execute(null);
        Shell.Settings.Tags!.Rows[0].NewName = "gateways";
    });

    private object PieceChosen()
    {
        InAProject();

        return After(() => Shell.ProjectView!.Select(Shell.ProjectView.AllNodes.First(node => node.Piece.Card is not null)));
    }

    /// <summary>The card of the piece chosen in the open project.</summary>
    public static WorkstreamCardViewModel? ChosenIn(ShellViewModel shell) =>
        shell.ProjectView?.Selection is PieceNodeViewModel node ? shell.Board.Card(node.Piece.CardKey) : null;

    // A project's card, whose worktrees archiving it looks for and removes.
    private object WithWorktrees()
    {
        object root = PieceChosen();
        staged.MakeWorktrees(ChosenIn(Shell)!.Workstream);

        return root;
    }

    private object SteppedBack()
    {
        string[] projects = [.. Shell.Board.ProjectCards.Take(2).Select(project => project.Name)];

        foreach (string project in projects)
        {
            After(() => Shell.Board.ProjectCards.First(card => card.Name == project).OpenCommand!.Execute(null));
        }

        return After(() => Shell.GoBackCommand.Execute(null));
    }

    private object NewWorkstreamFilledIn() => After(() =>
    {
        Shell.NewWorkstream.OpenCommand.Execute(null);
        Shell.NewWorkstream.Title = "Measure the cache";
        Shell.NewWorkstream.Prompt = "Find out whether it helps.";
        Shell.NewWorkstream.WorkingDirectory = Quiet.Workstream.WorkingDirectory;
    });

    private object PropertiesChanged() => After(() =>
    {
        WorkstreamCardViewModel card = Quiet;
        File.WriteAllText(HandoffPath.For(card.Workstream), "# Handover\n");
        Shell.SelectCardCommand.Execute(card);
        Shell.Drawer.EditSetupCommand.Execute(null);
        Shell.Drawer.Prompt = "Look at ABC-7, then carry on.";
        Shell.Drawer.NewDirectory = staged.Fixture.Folders.Reports;
        Shell.Drawer.NewJiraKey = "ABC-8";
    });

    private object SettingsTypedIn() => After(() =>
    {
        Shell.Settings.OpenCommand.Execute(null);
        Shell.Settings.TerminalExecutablePath = @"C:\tools\terminal.exe";
        Shell.Settings.ClaudeExecutablePath = @"C:\tools\claude.exe";
        Shell.Settings.HoldoutRemote = "https://example.com/holdouts";
        Shell.Settings.IdentityPrompt = "You are {title}.";
        Shell.Settings.AskValue = (_, _, _) => "3";
    });

    private object SecondStep()
    {
        staged.Window.Run(Shell.FirstRun.Open);

        return After(() => Shell.FirstRun.NextCommand.Execute(null));
    }

    private object YesterdaysReports()
    {
        After(() => Shell.Standup.OpenCommand.Execute(null));
        After(() => Shell.Standup.PreviousCommand.Execute(null));
        After(() => Shell.DayReport.OpenCommand.Execute(null));

        return After(() => Shell.DayReport.YesterdayCommand.Execute(null));
    }

    private object DutiesOnTheBoard()
    {
        Duties();

        return After(Shell.TickDuties);
    }

    private object DutyPaused()
    {
        DutiesViewModel opened = (DutiesViewModel)Duties();
        After(() => opened.PauseCommand.Execute(null));
        After(() => opened.Rows[0].IsTicked = true);

        return opened;
    }

    private object After(Action step)
    {
        staged.Window.Run(step);
        staged.Settle();

        return Shell;
    }

    private void TickOnly(WorkstreamCardViewModel ticked)
    {
        foreach (WorkstreamCardViewModel card in Shell.Board.Cards)
        {
            card.IsSelected = card == ticked;
        }
    }
}
