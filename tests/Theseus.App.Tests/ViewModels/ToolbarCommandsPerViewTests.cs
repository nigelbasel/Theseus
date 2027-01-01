using Theseus.App.ViewModels;
using Theseus.Model.Projects;
using Theseus.Tests.Projects;
using Theseus.ViewModels.Primitives;

namespace Theseus.Tests.ViewModels;

/// <summary>
/// The toolbar is the same in every view, so its buttons act on what is shown: the ticked cards on the board, the selected
/// piece's card in a project, and, on All projects, where no card can be selected, nothing, saying so.
/// </summary>
[TestFixture]
public class ToolbarCommandsPerViewTests
{
    private const string Project = "a-project";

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
        _fixture.Card("step");
        _fixture.Card("alone");
        _fixture.InstallHook();
        _projects.Write($"{Project}/{ProjectFile.FileName}", TestProjectsFolder.ProjectText("A project", body: Objective));
        _fixture.Settings.Settings = _fixture.Settings.Settings with { ProjectsFolder = _projects.Folder };
        _fixture.Shell.Reconcile.Run();

        Assert.That(SpinWait.SpinUntil(() =>
        {
            _fixture.Dispatcher.RunAll();

            return Shell.OpenAllProjectsCommand.CanExecute(null);
        }, TimeSpan.FromSeconds(10)), Is.True, "the project was never read");
    }

    [TearDown]
    public void TearDown()
    {
        _fixture.Dispose();
        _projects.Dispose();
    }

    private ShellViewModel Shell => _fixture.Shell;

    private ReasonedCommand[] OnCards => [Shell.PieceCards.Start, Shell.PieceCards.Stop, Shell.PieceCards.Pause, Shell.PieceCards.Archive, Shell.PieceCards.Focus];

    private static string? Why(ReasonedCommand command)
    {
        command.CanExecute(null);

        return command.WhyNot;
    }

    [Test]
    public void OnTheBoard_TheyActOnTheTickedCards()
    {
        Shell.Board.Card("alone")!.IsSelected = true;

        Assert.Multiple(() =>
        {
            Assert.That(Why(Shell.PieceCards.Start), Is.EqualTo(Why(Shell.StartSelectedCommand)));
            Assert.That(Why(Shell.PieceCards.Stop), Is.EqualTo("No ticked card has a session running."));
            Assert.That(Why(Shell.PieceCards.Pause), Is.Null);
            Assert.That(Why(Shell.PieceCards.Archive), Is.Null);
        });

        Shell.PieceCards.Pause.Execute(null);

        Assert.That(Shell.Board.Card("alone")!.IsPaused, Is.True);
    }

    [Test]
    public void OnTheBoard_WithNothingTicked_EachSaysWhatToDo()
    {
        Assert.That(OnCards.Select(Why), Is.All.Not.Null.And.All.Not.Empty);
    }

    [Test]
    public void InAProject_TheyActOnTheSelectedPiecesCard_AndNotOnATickedOne()
    {
        Shell.Board.Card("alone")!.IsSelected = true;
        Shell.OpenProject(Project);
        Shell.ProjectView!.Select(Shell.ProjectView.AllNodes.Single(node => node.Piece.CardKey == "step"));

        Shell.PieceCards.Pause.Execute(null);

        Assert.That((Shell.Board.Card("step")!.IsPaused, Shell.Board.Card("alone")!.IsPaused), Is.EqualTo((true, false)));
        Assert.That(Why(Shell.PieceCards.Archive), Is.Null);
    }

    [Test]
    public void InAProject_WithNoPieceSelected_EachSaysToSelectOne()
    {
        Shell.OpenProject(Project);
        Shell.ProjectView!.Select(null);

        Assert.That(OnCards.Select(Why), Is.All.EqualTo("Select a piece of work that has a workstream"));
    }

    [Test]
    public void OnAllProjects_TheyAreGreyed_EvenWithACardTickedOnTheBoard()
    {
        Shell.Board.Card("alone")!.IsSelected = true;
        Shell.OpenAllProjects();

        Assert.That(OnCards.Select(Why), Is.All.EqualTo("Open a project's tab to act on a card in it"));
        Assert.That(Why(Shell.ArchiveSelectedCommand), Is.Not.Null, "the menu acts on no card that is out of sight either");
    }

    [Test]
    public void CardActions_LeaveOutWhatTheToolbarHasAButtonFor()
    {
        Shell.OpenProject(Project);
        Shell.ProjectView!.Select(Shell.ProjectView.AllNodes.Single(node => node.Piece.CardKey == "step"));

        Assert.That(Shell.ProjectView.Properties!.ToolbarActions.Select(action => action.SpokenLabel),
            Has.None.AnyOf("Focus", "Start", "Stop", "Archive"));
        Assert.That(Shell.ProjectView.Properties.HasToolbarActions, Is.EqualTo(Shell.ProjectView.Properties.ToolbarActions.Count > 0));
    }

    [Test]
    public void InAProject_FoldAllFoldsItsPieces_AndUnfoldAllOpensThem()
    {
        Shell.OpenProject(Project);
        PieceNodeViewModel piece = Shell.ProjectView!.AllNodes.Single(node => node.Piece.CardKey == "step");

        Shell.ViewMenu.UnfoldAll.Execute(null);
        bool opened = piece.IsOpen;
        Shell.ViewMenu.FoldAll.Execute(null);

        Assert.That((opened, piece.IsOpen), Is.EqualTo((true, false)));
    }

    [Test]
    public void InAProject_ArchiveCard_ArchivesTheSelectedPiecesCardOnly()
    {
        Shell.OpenProject(Project);
        Shell.ProjectView!.Select(Shell.ProjectView.AllNodes.Single(node => node.Piece.CardKey == "step"));

        Shell.PieceCards.Archive.Execute(null);
        SpinWait.SpinUntil(() =>
        {
            _fixture.Dispatcher.RunAll();

            return Shell.Board.Stored("step")!.IsArchived;
        }, TimeSpan.FromSeconds(10));

        Assert.That((Shell.Board.Stored("step")!.IsArchived, Shell.Board.Stored("alone")!.IsArchived), Is.EqualTo((true, false)));
    }

    [Test]
    public void InAProject_WithTheArchiveShowing_ArchiveCardSaysSo_AndNotThatASessionIsRunning()
    {
        Shell.OpenProject(Project);
        Shell.ProjectView!.Select(Shell.ProjectView.AllNodes.Single(node => node.Piece.CardKey == "step"));
        Shell.PieceCards.Archive.Execute(null);
        Assert.That(SpinWait.SpinUntil(() =>
        {
            _fixture.Dispatcher.RunAll();

            return Shell.Board.Stored("step")!.IsArchived;
        }, TimeSpan.FromSeconds(10)), Is.True, "the card was never archived");
        Shell.Board.ShowArchived = true;
        Shell.ProjectView!.Select(Shell.ProjectView.AllNodes.Single(node => node.Piece.CardKey == "step"));

        Assert.That(Shell.Board.Card("step"), Is.Not.Null);
        Assert.That(Why(Shell.PieceCards.Archive), Is.EqualTo("The archive is showing: Restore selected puts cards back."));
    }

    [Test]
    public void CardActions_IsGreyedWithNoPieceSelected()
    {
        Shell.OpenProject(Project);
        Shell.ProjectView!.Select(null);

        Assert.That(Shell.ProjectView.Properties!.HasToolbarActions, Is.False);
    }

    [Test]
    public void SelectingAPiece_HasTheToolbarAskAgain()
    {
        Shell.OpenProject(Project);
        Shell.ProjectView!.Select(null);
        List<string> asked = [];
        Shell.PieceCards.Archive.CanExecuteChanged += (_, _) => asked.Add(Why(Shell.PieceCards.Archive) ?? "can run");
        Shell.ProjectView.PropertyChanged += (_, change) => asked.Add(change.PropertyName!);

        Shell.ProjectView.Select(Shell.ProjectView.AllNodes.Single(node => node.Piece.CardKey == "step"));

        Assert.That(asked, Is.SupersetOf(new[] { "can run", nameof(ProjectViewModel.Properties) }), "Card actions follows Properties");
    }

    [Test]
    public void OnMeasures_WhatFoldsThePiecesIsGreyed_AndComesBackWithThem()
    {
        Shell.OpenProject(Project);
        ReasonedCommand[] folding = [Shell.ViewMenu.FoldAll, Shell.ViewMenu.UnfoldAll, Shell.ProjectMenu.WhatNeedsAttention];
        int asked = 0;
        Shell.ViewMenu.FoldAll.CanExecuteChanged += (_, _) => asked++;

        Shell.ProjectView!.IsMeasures = true;

        Assert.That(asked, Is.GreaterThan(0));
        Assert.That(folding.Select(Why), Has.None.Null);

        Shell.ProjectView.IsGroupedByObjectives = true;

        Assert.That(Why(Shell.ProjectMenu.WhatNeedsAttention), Is.Null);
    }

    [Test]
    public void OnAllProjects_TheFoldButtonsActOnItsRows()
    {
        Shell.OpenAllProjects();
        KanbanRowViewModel row = Shell.AllProjectsView!.Rows.First();

        Shell.ViewMenu.FoldAll.Execute(null);

        Assert.That(Shell.AllProjectsView!.Rows.All(each => each.IsFolded), Is.True, row.ToString());

        Shell.ViewMenu.UnfoldAll.Execute(null);

        Assert.That(Shell.AllProjectsView!.Rows.Any(each => each.IsFolded), Is.False);
        Assert.That(Why(Shell.ViewMenu.ResetColumns), Is.Null);
        Assert.That(Why(Shell.ViewMenu.FoldIdle), Is.EqualTo("Only the board's cards are folded this way: open the board"));
    }

    [Test]
    public void OnTheBoard_ResetColumnsSaysWhereItWorks()
    {
        Assert.That(Why(Shell.ViewMenu.ResetColumns), Is.EqualTo("Only All projects has columns to reset: open All projects"));
    }

    [Test]
    public void RestoreSelected_NamesTheMenuItemAsItIs()
    {
        Assert.That(SelectionReasons.Restore(archiveShown: false, ticked: 1), Is.EqualTo("Show the archive first, with View › Show archived cards."));
    }
}
