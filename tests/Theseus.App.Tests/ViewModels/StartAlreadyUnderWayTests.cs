using Theseus.App.Services;
using Theseus.App.ViewModels;
using Theseus.Model.Projects;
using Theseus.Tests.Projects;

namespace Theseus.Tests.ViewModels;

/// <summary>Whoever asks for a start that is already under way hears that it was not theirs, and nothing is made twice.</summary>
[TestFixture]
public class StartAlreadyUnderWayTests
{
    private const string Card = "ledger-export";
    private const string Project = "ledger";

    private ShellFixture _fixture = null!;
    private TestProjectsFolder _projects = null!;

    private ShellViewModel Shell => _fixture.Shell;

    [SetUp]
    public void SetUp()
    {
        _projects = TestProjectsFolder.Create();
        _fixture = new ShellFixture(new DateTimeOffset(2026, 12, 17, 13, 36, 0, TimeSpan.Zero));
        _fixture.Settings.Settings = _fixture.Settings.Settings with { ProjectsFolder = _projects.Folder };
    }

    [TearDown]
    public void TearDown()
    {
        _fixture.Dispose();
        _projects.Dispose();
    }

    [Test]
    public void AnInstruction_ForACardStillOpening_IsRefusedAtOnce_NotReportedAsOnItsWay()
    {
        _fixture.Card(Card);
        Shell.Refresh();
        TaskCompletionSource<LaunchOutcome> opening = new();
        Shell.CardStarts.OffThread = (_, _) => opening.Task;
        WorkstreamCardViewModel card = Shell.Board.Card(Card)!;
        Shell.StartCardCommand.Execute(card);

        string? refused = Shell.StartWith(card, "More work.", "SentBack");

        Assert.That(refused, Does.Contain("is already starting"));
    }

    [Test]
    public void AllowingAStartThatNeverBegins_PutsThePauseBack_AndTheRequestCanBeAnsweredAgain()
    {
        _fixture.Card(Card);
        _fixture.Card("lead");
        Shell.Refresh();
        TaskCompletionSource<LaunchOutcome> opening = new();
        Shell.CardStarts.OffThread = (_, _) => opening.Task;
        WorkstreamCardViewModel card = Shell.Board.Card(Card)!;
        Shell.StartCardCommand.Execute(card);
        card.Workstream = card.Workstream.Pause();
        Shell.Board.Persist(card);
        string request = Shell.StartRequests.Ask(Card, "lead", "More work.", null).Request.Id;

        Shell.AnswerStartRequest(request, decided: true);
        bool isPaused = Shell.Board.Card(Card)!.Workstream.IsPaused;
        Shell.Say("Something else.");
        Shell.AnswerStartRequest(request, decided: true);

        Assert.Multiple(() =>
        {
            Assert.That(isPaused, Is.True);
            Assert.That(Shell.StartRequests.Find(request)!.IsPending, Is.True);
            Assert.That(Shell.Notice, Does.Contain("Your pause stands"), "the second answer is taken, not refused as still being carried out");
        });
    }

    [Test]
    public void AProjectWithNoLead_StartedAgainBeforeItIsReadAgain_GetsOneLead()
    {
        ProjectStarter.Start(_projects.Folder, new NewProjectDetails(Project, "Ledger", "Export the ledger.", "me/ledger"), _fixture.Stores.Method.StarterProject);
        Shell.Refresh();
        Assert.That(SpinWait.SpinUntil(() =>
        {
            _fixture.Dispatcher.RunAll();

            return Shell.Board.ProjectCards.Any();
        }, TimeSpan.FromSeconds(10)), Is.True, "the project was never read");
        ProjectCardViewModel project = Shell.Board.ProjectCards.Single();
        HeldReads held = new();
        Shell.ReadOffThread = held.Run;

        project.StartCommand!.Execute(null);
        held.LandOne();
        project.StartCommand!.Execute(null);
        held.LandAll();

        Assert.That(Shell.Board.Cards, Has.Exactly(1).Items);
    }
}
