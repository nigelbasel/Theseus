using Theseus.App.ViewModels;
using Theseus.Model.Domain;
using Theseus.Model.Projects;
using Theseus.Model.Settings;
using Theseus.Tests.Projects;

namespace Theseus.Tests.ViewModels;

/// <summary>
/// The board card and its drawer bind the same properties, all read from the card's one run state, so its Start, Stop,
/// stopping mark and words never disagree; and a project card offers neither Start nor Stop while one is under way.
/// </summary>
[TestFixture]
public class CardRunStatePlacesTests
{
    [Test]
    public void AStoppedCard_ShowsStartOnly_AndNoWords()
    {
        WorkstreamCardViewModel card = Card(SessionLifecycle.Ended);

        Assert.That(Faces(card), Is.EqualTo((true, false, false, string.Empty)));
    }

    [Test]
    public void ACardWhoseStartIsInFlight_ShowsStarting_WithNeitherStartNorStop()
    {
        WorkstreamCardViewModel card = Card(SessionLifecycle.NotStarted);
        card.IsLaunchInFlight = true;

        Assert.That(Faces(card), Is.EqualTo((false, false, false, "Starting…")));
    }

    [Test]
    public void ALaunchingCard_ShowsStarting_WithNeitherStartNorStop()
    {
        Assert.That(Faces(Card(SessionLifecycle.Launching)), Is.EqualTo((false, false, false, "Starting…")));
    }

    [Test]
    public void ARunningCard_ShowsStopOnly()
    {
        Assert.That(Faces(Card(SessionLifecycle.Idle)), Is.EqualTo((false, true, false, string.Empty)));
    }

    [Test]
    public void AStoppingCard_ShowsTheStoppingMarkAndWords_WithNeitherStartNorStop_UntilItsSessionHasEnded()
    {
        WorkstreamCardViewModel card = Card(SessionLifecycle.Running);
        card.StopAskedUtc = DateTimeOffset.UtcNow.AddMinutes(-1);

        Assert.That(Faces(card), Is.EqualTo((false, false, true, "Stopping…")));

        card.Lifecycle = SessionLifecycle.Ended;

        Assert.That(Faces(card), Is.EqualTo((true, false, false, string.Empty)));
    }

    [Test]
    public void AStaleRunStateLine_IsRaisedAgainOnTheNextRefresh_ThoughTheStopsTimeIsUnchanged()
    {
        WorkstreamCardViewModel card = Card(SessionLifecycle.Running);
        DateTimeOffset asked = DateTimeOffset.UtcNow - CardRunState.StopLimit - TimeSpan.FromMinutes(1);
        card.StopAskedUtc = asked;
        card.Workstream = card.Workstream with { Title = "renamed" };
        List<string?> raised = [];
        card.PropertyChanged += (_, change) => raised.Add(change.PropertyName);

        card.StopAskedUtc = asked;

        Assert.That((card.RunStateLine, raised.Contains(nameof(WorkstreamCardViewModel.RunStateLine))),
            Is.EqualTo(("Stopping: waiting on renamed to end", true)));
    }

    [Test]
    public void AnUnchangedRunState_IsNotRaisedAgain()
    {
        WorkstreamCardViewModel card = Card(SessionLifecycle.Running);
        DateTimeOffset asked = DateTimeOffset.UtcNow.AddMinutes(-1);
        card.StopAskedUtc = asked;
        List<string?> raised = [];
        card.PropertyChanged += (_, change) => raised.Add(change.PropertyName);

        card.StopAskedUtc = asked;

        Assert.That(raised, Does.Not.Contain(nameof(WorkstreamCardViewModel.RunStateLine)));
    }

    [Test]
    public void ACardWhoseStartFailed_NamesTheFailure_AndOffersStartAgain()
    {
        WorkstreamCardViewModel card = Card(SessionLifecycle.Ghost);
        card.StartFailure = "the terminal never ran the session";

        Assert.That(Faces(card), Is.EqualTo((true, false, false, "Failed to start: the terminal never ran the session")));
    }

    [Test]
    public void AFailureIsForgotten_OnceALaterStartRuns()
    {
        WorkstreamCardViewModel card = Card(SessionLifecycle.Ghost);
        card.StartFailure = "it timed out";
        card.Lifecycle = SessionLifecycle.Running;
        card.Lifecycle = SessionLifecycle.Ghost;

        Assert.That(card.RunState.Kind, Is.EqualTo(CardRunStateKind.Stopped));
    }

    [Test]
    public void AStartingProject_SaysHowManyStillToStart_AndIsChanging()
    {
        ProjectCardViewModel project = new ProjectCardViewModel("p", "Project P")
        {
            Standing = new ProjectStanding(TheseusSettings.Default, "p", "Project P", _ => false, DateTimeOffset.UtcNow, ["a", "b"], key => key == "a"),
        };

        Assert.Multiple(() =>
        {
            Assert.That((project.IsChanging, project.ShowsStanding, project.ShowsStandingLine), Is.EqualTo((true, false, true)));
            Assert.That(project.StandingLine, Is.EqualTo("Starting: 1 session still to start"));
            Assert.That(project.StopToolTip, Is.EqualTo("Project P is starting: 1 session still to start. Stop is offered once it has started."));
        });
    }

    private static (bool Start, bool Stop, bool Stopping, string Line) Faces(WorkstreamCardViewModel card) =>
        (card.ShowStart, card.ShowStop, card.ShowStopping, card.RunStateLine);

    private static WorkstreamCardViewModel Card(SessionLifecycle lifecycle) =>
        new(ProjectCards.Card("a-card")) { Lifecycle = lifecycle };
}
