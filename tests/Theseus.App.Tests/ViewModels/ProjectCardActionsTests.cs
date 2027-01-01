using Theseus.App.ViewModels;
using Theseus.Model.Domain;
using Theseus.Model.Projects;
using Theseus.Model.Settings;
using Theseus.Tests.Projects;
using Theseus.ViewModels.Primitives;

namespace Theseus.Tests.ViewModels;

/// <summary>A card inside a project is found, opened and stopped as easily as one on the main board.</summary>
[TestFixture]
public class ProjectCardActionsTests
{
    private const string Project = "a-project";

    private const string StepSession = "6f1c2a52-3f0e-4f0c-9d0e-1b2c3d4e5f60";

    private const string Objective =
        "## Phase 0: Start\n\n### Objective 0.1: Something\n- [ ] A criterion.\n\n**Pipeline:** feature\n"
        + "| Workstream | Slug | Branch | Repos |\n|---|---|---|---|\n| lead | lead | owner/lead | a-repo |\n| step | step | owner/step | a-repo |\n";

    private ShellFixture _fixture = null!;
    private TestProjectsFolder _projects = null!;

    [SetUp]
    public void SetUp()
    {
        _fixture = new ShellFixture(new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero));
        _projects = TestProjectsFolder.Create();
        _fixture.Card("lead");
        _fixture.Card("step", lastSessionId: StepSession);
        _fixture.InstallHook();
        _projects.Write($"{Project}/{ProjectFile.FileName}", TestProjectsFolder.ProjectText("A project", body: Objective));
        _fixture.Settings.Settings = _fixture.Settings.Settings with { ProjectsFolder = _projects.Folder };
        _fixture.Shell.Reconcile.Run();

        Assert.That(SpinWait.SpinUntil(() =>
        {
            _fixture.Dispatcher.RunAll();

            return Shell.OpenAllProjectsCommand.CanExecute(null);
        }, TimeSpan.FromSeconds(10)), Is.True, "the project was never read");

        Shell.ConfirmProjectCard = (_, _) => true;
        Shell.OpenProject(Project);
    }

    [TearDown]
    public void TearDown()
    {
        _fixture.Dispose();
        _projects.Dispose();
    }

    private ShellViewModel Shell => _fixture.Shell;

    private ProjectViewModel View => Shell.ProjectView!;

    private PieceNodeViewModel Box(string key) => View.AllNodes.Single(node => node.Piece.CardKey == key);

    private WorkstreamCardViewModel Card(string key) => Shell.Board.Card(key)!;

    private MenuEntryViewModel Item(string key, string label) => Box(key).MenuEntries.Single(entry => entry.SpokenLabel == label);

    private static string? Why(ReasonedCommand command)
    {
        command.CanExecute(null);

        return command.WhyNot;
    }

    private void StepRuns()
    {
        _fixture.Live(StepSession, "busy", _fixture.Clock.UtcNow);
        Shell.Refresh();

        Assert.That(Card("step").IsLive, Is.True);
    }

    [Test]
    public void ABoxsMenu_OffersTheMainBoardsCardActions_EachOnce_PropertiesFirst()
    {
        string[] labels = [.. Box("step").MenuEntries.Select(entry => entry.SpokenLabel)];

        Assert.That(labels, Is.SupersetOf(new[]
        {
            "Properties", "Start", "Resume the last conversation", "Start fresh from the handoff", "Stop", "Pause", "Exit session", "Block",
            "Duties…", "Spawn follow-on…", "Rename handover to match title", "Archive", "Remove from project",
        }));
        Assert.That(labels, Is.Unique);
        Assert.That(Box("step").MenuEntries[0].IsDefault, Is.True);
    }

    [Test]
    public void AnItemThatDoesNotApply_IsGreyed_SayingWhy()
    {
        Assert.Multiple(() =>
        {
            foreach (string label in new[] { "Stop", "Resume the last conversation", "Exit session", "Rename handover to match title" })
            {
                MenuEntryViewModel item = Item("step", label);

                Assert.That(item.Command.CanExecute(null), Is.False, label);
                Assert.That(item.Note, Is.Not.Empty.And.Not.Null, label);
            }

            Assert.That(Item("step", "Stop").Note, Is.EqualTo($"{Card("step").Title} has no session to stop"));
        });
    }

    [Test]
    public void TheMenu_SaysWhatIsSoAsItOpens()
    {
        StepRuns();

        Assert.Multiple(() =>
        {
            Assert.That(Item("step", "Stop").Command.CanExecute(null), Is.True);
            Assert.That(Item("step", "Start").Note, Is.EqualTo($"{Card("step").Title} is running"));
            Assert.That(Item("lead", "Stop").Command.CanExecute(null), Is.False);
        });
    }

    [Test]
    public void EachItem_HasAnAccessKeyOfItsOwn()
    {
        string[] headers = [.. Box("step").MenuEntries.Select(entry => entry.Header)];
        char[] keys = [.. headers.Where(header => header.Contains('_', StringComparison.Ordinal)).Select(header => char.ToUpperInvariant(header[header.IndexOf('_', StringComparison.Ordinal) + 1]))];

        Assert.That(keys, Has.Length.EqualTo(headers.Length), string.Join(", ", headers));
        Assert.That(keys, Is.Unique);
    }

    [Test]
    public void Pause_AndProperties_ActOnTheBoxsCard()
    {
        Item("step", "Pause").Command.Execute(null);

        Assert.That(Card("step").IsPaused, Is.True);
        Assert.That(Card("lead").IsPaused, Is.False);
        Assert.That(Item("step", "Unpause").Command.CanExecute(null), Is.True);

        Item("step", "Properties").Command.Execute(null);

        Assert.That(Shell.Drawer.Card?.Key, Is.EqualTo("step"));
    }

    [Test]
    public void StopCard_IsOffWithAReason_UntilAPieceWhoseCardRunsIsSelected()
    {
        View.Select(null);

        Assert.That(Why(Shell.PieceCards.Stop), Is.EqualTo("Select a piece of work that has a workstream"));

        StepRuns();
        View.Select(Box("lead"));

        Assert.That(Why(Shell.PieceCards.Stop), Is.EqualTo($"{Card("lead").Title} has no session to stop"));

        View.Select(Box("step"));

        Assert.Multiple(() =>
        {
            Assert.That(Why(Shell.PieceCards.Stop), Is.Null);
            Assert.That(Why(Shell.PieceCards.Start), Is.EqualTo($"{Card("step").Title} is running"));
            Assert.That(View.Properties!.ToolbarActions.Select(action => action.SpokenLabel), Has.None.Matches<string>(label => label.StartsWith("Start", StringComparison.Ordinal) || label == "Stop"),
                "the toolbar names them Start card and Stop card");
        });
    }

    [Test]
    public void StopCard_AsksTheSelectedPiecesSession_AndNoOther()
    {
        StepRuns();
        View.Select(Box("step"));

        Shell.PieceCards.Stop.Execute(null);

        Assert.That(_fixture.Stores.StopRequests.Waiting(StepSession)?.WorkstreamKey, Is.EqualTo("step"));
    }

    [Test]
    public void StopOnTheMenu_AsksTheBoxsSession_WhateverIsSelected()
    {
        StepRuns();
        View.Select(Box("lead"));

        Item("step", "Stop").Command.Execute(null);

        Assert.That(_fixture.Stores.StopRequests.Waiting(StepSession)?.WorkstreamKey, Is.EqualTo("step"));
    }

    [TestCase("step")]
    [TestCase("the-title")]
    [TestCase("ND-4321")]
    [TestCase("a-tag")]
    public void Search_FindsACardInTheProject_ByAnyOfItsDetails_AsTheMainBoardDoes(string typed)
    {
        Card("step").Workstream = Card("step").Workstream with { Title = "the-title", JiraKeys = ["ND-4321"], Tags = ["a-tag"] };

        Shell.Board.Search.Text = typed;

        Assert.That(Shell.Board.IsMatch(Card("step")), Is.True, "the main board's answer");
        Assert.That(View.SearchHits, Does.Contain(Box("step")));
        Assert.That(View.SearchHits, Does.Not.Contain(Box("lead")));
    }

    [Test]
    public void OpeningTheMatch_OpensTheFoundCardsDetails()
    {
        Shell.Board.Search.Text = "step";
        Assert.That(Shell.OpenMatchCommand.CanExecute(null), Is.False, "no match is selected yet");

        Shell.NextMatchCommand.Execute(null);
        Assert.That(Shell.OpenMatchCommand.CanExecute(null), Is.True);
        Shell.OpenMatchCommand.Execute(null);

        Assert.That(Shell.Drawer.Card?.Key, Is.EqualTo("step"));
    }

    [Test]
    public void ASelectedCardTheSearchDoesNotFind_IsNotOpenedAsItsMatch()
    {
        View.Select(Box("lead"));
        Shell.Board.Search.Text = "step";

        Assert.That(Shell.OpenMatchCommand.CanExecute(null), Is.False);
    }

    [Test]
    public void FindNext_PassesOverABoxActiveOnlyHides()
    {
        StepRuns();
        Shell.Board.ShowsActiveOnly = true;
        Shell.Board.Search.Text = "e";

        Assert.That(View.SearchHits, Does.Contain(Box("lead")), "found, though hidden");

        for (int press = 0; press < 2; press++)
        {
            Shell.NextMatchCommand.Execute(null);

            Assert.That(View.Selection, Is.SameAs(Box("step")), "the lead does nothing, so it is hidden");
        }
    }

    [Test]
    public void SelectingABox_TellsTheToolbarAtOnce()
    {
        StepRuns();
        View.Select(Box("lead"));
        int asked = 0;
        Shell.PieceCards.Stop.CanExecuteChanged += (_, _) => asked++;

        View.Select(Box("step"));

        Assert.That(asked, Is.GreaterThan(0));
    }

    [Test]
    public void AltEnter_OpensTheSelectedPiecesCard()
    {
        Assert.That(Shell.PropertiesCommand.CanExecute(null), Is.False);

        View.Select(Box("step"));
        Shell.PropertiesCommand.Execute(null);

        Assert.That(Shell.Drawer.Card?.Key, Is.EqualTo("step"));
    }

    [Test]
    public void ResumeAndRename_SayWhatKeepsThemOff()
    {
        Card("lead").Workstream = Card("lead").Workstream with { Title = "Another title" };

        Assert.Multiple(() =>
        {
            Assert.That(Item("lead", "Resume the last conversation").Note, Is.EqualTo("Another title has no conversation to resume"));
            Assert.That(Item("lead", "Rename handover to match title").Note, Does.Contain("is not there to rename"));
        });
    }

    [Test]
    public void WithTheArchivedCardsShown_ABoxsCardCommandsSayHowToReachItsCard()
    {
        Shell.Board.ShowArchived = true;
        Shell.Refresh();
        View.Select(Box("step"));

        string why = "The board is showing archived cards: turn off View > Show archived cards to act on Card step";

        Assert.Multiple(() =>
        {
            Assert.That(Why(Shell.PieceCards.Stop), Is.EqualTo(why));
            Assert.That(Item("step", "Stop").Note, Is.EqualTo(why));
        });
    }

    [Test]
    public void StartCard_AsksToStartTheSelectedPiecesCard_AndNoOther()
    {
        List<string> asked = [];
        Shell.ConfirmProjectCard = (question, _) =>
        {
            asked.Add(question);

            return false;
        };
        View.Select(Box("step"));

        Shell.PieceCards.Start.Execute(null);

        Assert.That(asked.Count + _fixture.Runs.Count(run => run.WorkstreamKey == "step"), Is.EqualTo(1));
        Assert.That(_fixture.Runs.Where(run => run.WorkstreamKey != "step"), Is.Empty);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void StartingACardOfAStoppedProject_FromItsBox_StartsThatCardAlone(bool onTheToolbar)
    {
        _fixture.Settings.Settings = ProjectStops.Stop(_fixture.Settings.Settings, Project, new ProjectStopping(_fixture.Clock.UtcNow)) with
        {
            ProjectRunStates = new Dictionary<string, IReadOnlyList<string>> { [Project] = ["lead", "step"] },
        };
        Shell.Refresh();
        Assert.That(SpinWait.SpinUntil(() =>
        {
            _fixture.Dispatcher.RunAll();

            return Card("step").StopReason?.Kind == WhyStoppedKind.ProjectStopped;
        }, TimeSpan.FromSeconds(10)), Is.True, "its project is stopped");
        View.Select(Box("step"));

        (onTheToolbar ? Shell.PieceCards.Start : Item("step", "Start").Command).Execute(null);

        Assert.That(_fixture.Runs.Select(run => run.WorkstreamKey), Is.EqualTo(new[] { "step" }));
        Assert.That(_fixture.Settings.Settings.ProjectRunStates, Does.ContainKey(Project), "the project stays stopped");

        _fixture.Live(_fixture.Runs.Single().ClaudeSessionId, "busy", _fixture.Clock.UtcNow.AddMinutes(1));
        Shell.Refresh();
        _fixture.Dispatcher.RunAll();

        Assert.That(Card("step").Run.State.CanStop, Is.True, "it runs, and is not shown as stopping with its project");
    }

    [Test]
    public void AVerifierWhoseTabIsRefusedLate_GivesThatReason_AndNoneWhileItOpens()
    {
        string holdout = Path.Combine(_projects.Folder, "holdout");
        Directory.CreateDirectory(Path.Combine(holdout, "scenarios"));
        File.WriteAllText(Path.Combine(holdout, "scenarios", "stop.md"), "Checks: step");
        _fixture.Settings.Settings = _fixture.Settings.Settings with { ProjectHoldoutFolders = new Dictionary<string, string> { [Project] = holdout }, ProjectRunModes = new Dictionary<string, RunMode> { [Project] = RunMode.Tab } };
        Shell.Refresh();
        _fixture.Dispatcher.RunAll();
        _fixture.Processes.Takes = () => throw new InvalidOperationException("Access is denied");
        TaskCompletionSource opening = new TaskCompletionSource();
        Shell.CardStarts.OffThread = async (_, open) =>
        {
            await opening.Task;

            return open();
        };

        Card("step").VerifyWithHoldoutsCommand!.Execute(null);
        WorkstreamCardViewModel verifier = Shell.Board.Cards.Single(card => card.Workstream.Role == WorkstreamRole.Verifier);

        Assert.That(Shell.CardStarts.IsStarting(verifier.Key), Is.True);
        Assert.That(Shell.PieceCardOf(verifier).StartFailure, Is.Null, "it is starting");

        opening.SetResult();

        Assert.That(() => Shell.PieceCardOf(verifier).StartFailure, Does.Contain("Access is denied").After(5000, 20));
    }

    [Test]
    public void APieceWhoseCardIsNotOnTheBoard_IsFound_ButNotOfferedToOpen()
    {
        Shell.Board.ShowArchived = true;
        Shell.Refresh();
        Shell.Board.Search.Text = "step";
        View.Select(Box("step"));

        Assert.That(View.SearchHits, Does.Contain(Box("step")));
        Assert.That(Shell.OpenMatchCommand.CanExecute(null), Is.False);
    }

    [Test]
    public void FindNext_AndPrevious_GoToEachMatchInTheProject_AndWrap()
    {
        Assert.That(Shell.NextMatchCommand.CanExecute(null), Is.False, "nothing is searched for");

        Shell.Board.Search.Text = "e";

        PieceNodeViewModel[] hits = [.. View.AllNodes.Where(View.SearchHits.Contains)];
        Assert.That(hits, Has.Length.EqualTo(2));

        Shell.NextMatchCommand.Execute(null);

        Assert.That(View.Selection, Is.SameAs(hits[0]));
        Assert.That(View.ScrollTarget, Is.SameAs(hits[0]), "scrolled to");

        Shell.NextMatchCommand.Execute(null);
        Assert.That(View.Selection, Is.SameAs(hits[1]));

        Shell.NextMatchCommand.Execute(null);
        Assert.That(View.Selection, Is.SameAs(hits[0]));

        Shell.PreviousMatchCommand.Execute(null);
        Assert.That(View.Selection, Is.SameAs(hits[1]));
    }
}
