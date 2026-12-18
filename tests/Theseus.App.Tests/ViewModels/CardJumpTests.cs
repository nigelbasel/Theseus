using Theseus.App.ViewModels;
using Theseus.Model.Domain;
using Theseus.Model.Links;
using Theseus.Model.Projects;
using Theseus.Tests.Projects;

namespace Theseus.Tests.ViewModels;

/// <summary>Open its card goes to the card itself, on the board or in its project, never only its Properties.</summary>
[TestFixture]
public class CardJumpTests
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
        _fixture.Card("ad-hoc");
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

    private PieceNodeViewModel? SelectedBox => Shell.ProjectView?.Selection as PieceNodeViewModel;

    [Test]
    public void AProjectsCard_IsSelectedInItsProjectsView_WhichIsOpened_WithItsActions()
    {
        new CardJump(Shell).To("step");

        Assert.Multiple(() =>
        {
            Assert.That(Shell.ProjectView?.Name, Is.EqualTo(Project));
            Assert.That(SelectedBox?.Piece.CardKey, Is.EqualTo("step"));
            Assert.That(SelectedBox?.Actions, Is.Not.Empty);
            Assert.That(Shell.ProjectView?.ScrollTarget, Is.SameAs(SelectedBox), "the view scrolls to it");
            Assert.That(Shell.Drawer.Card, Is.Null, "Properties is not what was asked for");
        });
    }

    [Test]
    public void ItsWaitsOpenItsCard_GoesThereToo_FromItsOwnProject()
    {
        Shell.OpenProject(Project);

        Shell.ProjectView!.Actions.OpenCard("step");

        Assert.That(SelectedBox?.Piece.CardKey, Is.EqualTo("step"));
        Assert.That(Shell.Drawer.Card, Is.Null);
    }

    [Test]
    public void ACardHiddenByTheBoardsSearch_IsShown()
    {
        Shell.Board.Search.Text = "lead";
        Shell.Board.Search.HideRest = true;

        new CardJump(Shell).To("step");

        Assert.That(SelectedBox?.IsShown, Is.True);
    }

    [Test]
    public void AMainBoardCard_IsSelectedAndScrolledToOnTheBoard_WithTheProjectClosed()
    {
        object? scrolledTo = null;
        Shell.MatchShown += card => scrolledTo = card;
        Shell.Board.Card("lead")!.IsSelected = true;
        Shell.OpenProject(Project);

        new CardJump(Shell).To("ad-hoc");

        Assert.Multiple(() =>
        {
            Assert.That(Shell.IsBoardShown, Is.True);
            Assert.That(Shell.Board.Cards.Where(card => card.IsSelected).Select(card => card.Key), Is.EqualTo(new[] { "ad-hoc" }), "no other card stays selected");
            Assert.That(scrolledTo, Is.SameAs(Shell.Board.Card("ad-hoc")));
            Assert.That(Shell.Drawer.Card, Is.Null);
        });
    }

    [Test]
    public void ARefusedStartsOpenCard_GoesThereToo()
    {
        Shell.Chains = new ChainsViewModel(new LinkBook(new LinkStateStore(Path.Combine(_fixture.Folders.Data, "links.json")), _fixture.Clock),
            () => [.. Shell.Board.Cards], () => "briefs", () => { }, _ => { });
        string empty = Directory.CreateDirectory(Path.Combine(_fixture.Folders.Data, "no-clones")).FullName;
        _fixture.Settings.Settings = _fixture.Settings.Settings with { ClonesFolder = empty, WorktreesFolder = empty };
        Shell.Board.Card("step")!.ResumeCommand!.Execute(null);

        Assert.That(SpinWait.SpinUntil(() =>
        {
            _fixture.Dispatcher.RunAll();

            return Shell.Chains.WaitingForYou.StartRefusals.Count > 0;
        }, TimeSpan.FromSeconds(10)), Is.True, "its repo has no clone, so its start is refused");

        Shell.Chains.WaitingForYou.StartRefusals.Single().Show!.Execute(null);

        Assert.That(SelectedBox?.Piece.CardKey, Is.EqualTo("step"));
        Assert.That(Shell.Drawer.Card, Is.Null);
    }

    [Test]
    public void WhileTheArchiveIsShown_ACurrentCard_BringsTheBoardBack()
    {
        Shell.Board.ShowArchived = true;

        new CardJump(Shell).To("ad-hoc");

        Assert.That(Shell.Board.ShowArchived, Is.False);
        Assert.That(Shell.Board.Card("ad-hoc")?.IsSelected, Is.True);
    }

    [Test]
    public void WhileTheArchiveIsShown_AProjectsCard_IsStillFoundInItsProject_WhichStaysOpen()
    {
        Shell.Board.ShowArchived = true;
        Shell.OpenProject(Project);

        new CardJump(Shell).To("step");

        Assert.That(Shell.ProjectView?.Name, Is.EqualTo(Project));
        Assert.That(SelectedBox?.Piece.CardKey, Is.EqualTo("step"));
    }

    [Test]
    public void AnArchivedProjectCard_IsShownInItsProject_WithoutLeavingTheBoardOnItsArchive()
    {
        Shell.Board.SetArchived(Shell.Board.Card("step")!, archived: true);

        new CardJump(Shell).To("step");

        Assert.That(Shell.ProjectView?.Name, Is.EqualTo(Project));
        Assert.That(SelectedBox?.Piece.CardKey, Is.EqualTo("step"));
        Assert.That(Shell.Board.ShowArchived, Is.False);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void ACheckCard_IsFoundAtTheStepItChecks(bool isArchiveShown)
    {
        _fixture.Card("tests-of-step");
        Shell.Board.Refresh();
        WorkstreamCardViewModel card = Shell.Board.Card("tests-of-step")!;
        card.Workstream = card.Workstream with { Role = WorkstreamRole.Tester, ChecksFor = "step" };
        Shell.Board.Persist(card);
        Shell.Refresh();
        _fixture.Dispatcher.RunAll();
        Shell.Board.ShowArchived = isArchiveShown;

        new CardJump(Shell).To("tests-of-step");

        Assert.That(Shell.ProjectView?.Name, Is.EqualTo(Project));
        Assert.That(SelectedBox?.Piece.CardKey, Is.EqualTo("step"));
    }

    [Test]
    public void ACardNoLongerOnTheBoard_IsSaid()
    {
        new CardJump(Shell).To("gone");

        Assert.That(Shell.Notice, Does.Contain("gone is no longer on the board"));
    }
}
