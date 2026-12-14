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
    private static readonly DateTimeOffset Noon = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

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
        card.Run.IsLaunchInFlight = true;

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
        card.Run.Now = Noon;
        card.Run.StopAskedUtc = Noon.AddMinutes(-1);

        Assert.That(Faces(card), Is.EqualTo((false, false, true, "Stopping…")));

        card.Lifecycle = SessionLifecycle.Ended;

        Assert.That(Faces(card), Is.EqualTo((true, false, false, string.Empty)));
    }

    [Test]
    public void AStopThatOverrunsItsLimit_IsSaidOnTheNextRefresh_ThoughTheStopsTimeIsUnchanged()
    {
        WorkstreamCardViewModel card = Card(SessionLifecycle.Running);
        card.Run.Now = Noon;
        card.Run.StopAskedUtc = Noon.AddMinutes(-1);
        List<string?> raised = [];
        card.Run.PropertyChanged += (_, change) => raised.Add(change.PropertyName);

        card.Run.Now = Noon + CardRunState.StopLimit;

        Assert.That((card.Run.Line, raised.Contains(nameof(CardRunFace.Line))), Is.EqualTo(("Stopping: waiting on a-card to end", true)));
    }

    [Test]
    public void AnUnchangedRunState_IsNotRaisedAgain()
    {
        WorkstreamCardViewModel card = Card(SessionLifecycle.Running);
        card.Run.Now = Noon;
        card.Run.StopAskedUtc = Noon.AddMinutes(-1);
        List<string?> raised = [];
        card.Run.PropertyChanged += (_, change) => raised.Add(change.PropertyName);

        card.Run.StopAskedUtc = Noon.AddMinutes(-1);
        card.Run.Now = Noon.AddMinutes(1);

        Assert.That(raised, Does.Not.Contain(nameof(CardRunFace.Line)));
    }

    [Test]
    public void ACardWhoseStartFailed_NamesTheFailure_AndOffersStartAgain()
    {
        WorkstreamCardViewModel card = Card(SessionLifecycle.Ghost);
        card.Run.StartFailure = "the terminal never ran the session";

        Assert.That(Faces(card), Is.EqualTo((true, false, false, "Failed to start: the terminal never ran the session")));
    }

    [Test]
    public void AFailureIsForgotten_OnceALaterStartRuns()
    {
        WorkstreamCardViewModel card = Card(SessionLifecycle.Ghost);
        card.Run.StartFailure = "it timed out";
        card.Lifecycle = SessionLifecycle.Running;
        card.Lifecycle = SessionLifecycle.Ghost;

        Assert.That(card.Run.State.Kind, Is.EqualTo(CardRunStateKind.Stopped));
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
        (card.Run.ShowStart, card.Run.ShowStop, card.Run.ShowStopping, card.Run.Line);

    private static WorkstreamCardViewModel Card(SessionLifecycle lifecycle) =>
        new(ProjectCards.Card("a-card")) { Lifecycle = lifecycle };
}
