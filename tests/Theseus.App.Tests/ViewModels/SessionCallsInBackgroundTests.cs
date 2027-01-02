using Theseus.App.Services;
using Theseus.App.ViewModels;
using Theseus.Model.Domain;

namespace Theseus.Tests.ViewModels;

/// <summary>What one session asks of another card gives the window back while the tab opens, or while the session's files are read and written.</summary>
[TestFixture]
public class SessionCallsInBackgroundTests
{
    private const string Session = "a1b2c3d4-0000-4000-8000-000000000001";
    private static readonly DateTimeOffset Nine = new(2026, 12, 31, 9, 0, 0, TimeSpan.Zero);

    private HeldReads _held = null!;
    private ShellFixture _fixture = null!;

    private ShellViewModel Shell => _fixture.Shell;

    private WorkstreamCardViewModel Card => Shell.Board.Card("one")!;

    [SetUp]
    public void SetUp()
    {
        _held = new HeldReads();
        _fixture = new ShellFixture(Nine);
        _fixture.Card("lead");
    }

    [TearDown]
    public void TearDown() => _fixture.Dispose();

    [Test]
    public void AStart_IsAnsweredOnceItsTabHasOpened()
    {
        Stopped();
        TaskCompletionSource<LaunchOutcome> opening = new();
        Func<LaunchOutcome>? open = null;
        Shell.CardStarts.OffThread = (_, launch) =>
        {
            open = launch;

            return opening.Task;
        };

        Task<string?> asked = Shell.WorkstreamControl.Start("one", "More work.", "lead");
        (bool IsAnswered, int Runs) meanwhile = (asked.IsCompleted, _fixture.Runs.Count);
        opening.SetResult(open!());

        Assert.Multiple(() =>
        {
            Assert.That(meanwhile, Is.EqualTo((false, 0)));
            Assert.That((Answer(asked), _fixture.Runs.Count), Is.EqualTo(((string?)null, 1)));
            Assert.That(Events(), Has.Some.StartsWith("Started by Card lead: More work."));
        });
    }

    [Test]
    public void AResumeThatOpensNothing_PutsThePauseBack_ButNotOverOneTheUserMadeMeanwhile([Values] bool isPausedByTheUser)
    {
        Stopped();
        Assert.That(Answer(Shell.WorkstreamControl.Pause("one", "lead", "later")), Is.Null);
        TaskCompletionSource<LaunchOutcome> opening = new();
        Shell.CardStarts.OffThread = (_, _) => opening.Task;

        Task<string?> asked = Shell.WorkstreamControl.Resume("one", null, "lead");

        if (isPausedByTheUser)
        {
            Card.Workstream = Card.Workstream.WithHold(CardHold.ByOwner);
            Shell.Board.Persist(Card);
        }

        opening.SetException(new IOException("the disk is gone"));

        Assert.That(Answer(asked), Does.StartWith("Card one did not start: ").And.Contain("the disk is gone"));
        Assert.That((Card.Workstream.IsPaused, Card.Workstream.PausedBy), Is.EqualTo((true, isPausedByTheUser ? null : "lead")));
    }

    [Test]
    public void AStopOrPauseOfACardWhoseTabIsStillOpening_IsRefused_SinceItCannotReachIt()
    {
        Stopped();
        TaskCompletionSource<LaunchOutcome> opening = new();
        Shell.CardStarts.OffThread = (_, _) => opening.Task;
        Task<string?> started = Shell.WorkstreamControl.Start("one", null, "lead");

        Assert.That(started.IsCompleted, Is.False);
        Assert.That(Answer(Shell.WorkstreamControl.Stop("one", "lead")), Is.EqualTo("Card one is starting: ask again once its session is open."));
        Assert.That(Answer(Shell.WorkstreamControl.Pause("one", "lead", null)), Is.EqualTo("Card one is starting: ask again once its session is open."));
        Assert.That(Card.Workstream.IsPaused, Is.False);
    }

    [Test]
    public void APauseOfACardWhoseSessionHasGoneFromItsOpenTab_IsNotTakenForAStart()
    {
        Stopped();
        Assert.That(Answer(Shell.WorkstreamControl.Start("one", null, "lead")), Is.Null);
        Assert.That(Answer(Shell.WorkstreamControl.Pause("one", "lead", null)), Does.Contain("is starting"), "its session has not shown yet");
        string session = Card.Workstream.LastSessionId!;
        _fixture.Live(session, "idle", Nine);
        Shell.Refresh();
        _fixture.Gone(session);
        Shell.Refresh();
        Assert.That(Card.IsLive, Is.False, "the test needs its session gone");

        Assert.That(Answer(Shell.WorkstreamControl.Pause("one", "lead", null)), Is.Null);
        Assert.That(Card.Workstream.IsPaused, Is.True);
    }

    [Test]
    public void AStartWhoseSessionOpened_IsAnsweredAsStarted_EvenWhenTheCardCannotBeBroughtUpToDate()
    {
        Stopped();
        Shell.CardStarts.OffThread = (_, open) => Task.FromResult(open());
        bool isBroken = false;
        Card.PropertyChanged += (_, _) =>
        {
            if (!isBroken && Card.Workstream.LastSessionId is not null)
            {
                isBroken = true;

                throw new InvalidOperationException("the card cannot show it");
            }
        };

        Assert.That(Answer(Shell.WorkstreamControl.Start("one", null, "lead")), Is.Null);
        Assert.That((isBroken, _fixture.Runs.Count), Is.EqualTo((true, 1)));
    }

    [Test]
    public void AStop_IsWrittenInTheBackground_AndAnsweredOnceItIs()
    {
        Open("busy");
        _fixture.InstallHook();
        HoldWhatIsAskedNext();

        Task<string?> asked = Shell.WorkstreamControl.Stop("one", "lead");
        (bool IsAnswered, string Shown, object? Request) meanwhile = (asked.IsCompleted, Shell.BusyLine.Text, _fixture.Stores.StopRequests.Waiting(Session));
        _held.LandAll();

        Assert.Multiple(() =>
        {
            Assert.That(meanwhile, Is.EqualTo((false, "Asking Card one to stop…", (object?)null)));
            Assert.That(Answer(asked), Is.Null);
            Assert.That(_fixture.Stores.StopRequests.Waiting(Session), Is.Not.Null);
            Assert.That(Events(), Has.Some.StartsWith("Asked to stop by Card lead"));
        });
    }

    [Test]
    public void AStopWithoutTheStopHook_SaysTheUserMustStopIt()
    {
        Open("busy");

        Assert.That(Answer(Shell.WorkstreamControl.Stop("one", "lead")),
            Is.EqualTo("Theseus's stop hook is not installed, so Card one cannot be asked to stop from here; the user must stop it."));
        Assert.That(_fixture.Stores.StopRequests.Waiting(Session), Is.Null);
    }

    [Test]
    public void AStopWhoseRequestCannotBeWritten_SaysSo()
    {
        Open("busy");
        _fixture.InstallHook();
        Directory.Delete(_fixture.Folders.StopRequests, recursive: true);
        File.WriteAllText(_fixture.Folders.StopRequests, "in the way");

        Assert.That(Answer(Shell.WorkstreamControl.Stop("one", "lead")), Does.StartWith("Card one was not asked to stop: "));
    }

    [Test]
    public void MoreWorkForAnOpenSession_IsLeftForItInTheBackground()
    {
        Open("idle");
        _fixture.InstallHook();
        HoldWhatIsAskedNext();

        Task<string?> asked = Shell.WorkstreamControl.Start("one", "The chips.", "lead");
        (bool IsAnswered, string Shown, object? Told) meanwhile = (asked.IsCompleted, Shell.BusyLine.Text, _fixture.Stores.Tells.Waiting(Session));
        _held.LandAll();

        Assert.Multiple(() =>
        {
            Assert.That(meanwhile, Is.EqualTo((false, "Handing Card one more work…", (object?)null)));
            Assert.That(_fixture.Stores.Tells.Waiting(Session)?.Text, Is.EqualTo("Card lead hands you more work: The chips."));
            Assert.That(Answer(asked), Does.Contain("could not be woken"), "no console of that process is here to type into");
        });
    }

    private void Stopped()
    {
        _fixture.Card("one");
        Shell.Refresh();
    }

    private void Open(string status)
    {
        _fixture.Card("one", lastSessionId: Session);
        _fixture.Live(Session, status, Nine.AddMinutes(-5));
        Shell.Refresh();
        Assert.That(Card.IsLive, Is.True, "the test needs its session open");
    }

    // A refresh's own background work would be named on the busy line beside the call's.
    private void HoldWhatIsAskedNext()
    {
        Assert.That(() => Shell.BusyLine.IsBusy, Is.False.After(10000, 10), Shell.BusyLine.Text);
        Shell.ReadOffThread = _held.Run;
    }

    private IEnumerable<string> Events() => _fixture.Stores.CardEvents.For("one").Select(each => each.Text);

    private static string? Answer(Task<string?> asked)
    {
        Assert.That(asked.IsCompleted, Is.True, "the call was not answered");

        return asked.GetAwaiter().GetResult();
    }
}
