using Theseus.App.Services;
using Theseus.App.ViewModels;
using Theseus.Model.Domain;

namespace Theseus.Tests.ViewModels;

/// <summary>
/// The cards one press starts open one after another off the window's thread, each named on the busy line while it opens,
/// and each is applied as it opens.
/// </summary>
[TestFixture]
public class CardStartsTests
{
    [Test]
    public void EachCard_IsNamedOnTheBusyLine_WhileItOpens_AndAppliedOnceItHas()
    {
        BusyLineViewModel line = new();
        List<TaskCompletionSource<LaunchOutcome>> opening = [];
        CardStarts starts = new(line) { OffThread = _ => Add(opening) };
        List<string> applied = [];
        bool finished = false;

        starts.Run([Start("first"), Start("second")], inPlace: false, _ => { }, (start, _) => applied.Add(start.Workstream.Key), () => finished = true);
        string whileTheFirstOpens = line.Text;
        int appliedBeforeItOpened = applied.Count;
        opening[0].SetResult(Opened("first"));
        string whileTheSecondOpens = line.Text;
        opening[1].SetResult(Opened("second"));

        Assert.Multiple(() =>
        {
            Assert.That(whileTheFirstOpens, Is.EqualTo("Starting 1 of 2: first…"));
            Assert.That(appliedBeforeItOpened, Is.Zero);
            Assert.That(whileTheSecondOpens, Is.EqualTo("Starting 2 of 2: second…"));
            Assert.That(applied, Is.EqualTo(new[] { "first", "second" }));
            Assert.That(finished, Is.True);
            Assert.That(line.IsBusy, Is.False);
        });
    }

    [Test]
    public void TheNextCard_IsNotOpened_UntilTheOneBeforeItHas()
    {
        List<TaskCompletionSource<LaunchOutcome>> opening = [];
        CardStarts starts = new(new BusyLineViewModel()) { OffThread = _ => Add(opening) };

        starts.Run([Start("first"), Start("second")], inPlace: false, _ => { }, (_, _) => { }, () => { });

        Assert.That(opening, Has.Count.EqualTo(1));
    }

    [Test]
    public void ALaunchThatThrows_IsAppliedAsRefused_AndTheRestStillOpen()
    {
        CardStarts starts = new(new BusyLineViewModel()) { OffThread = open => Task.FromException<LaunchOutcome>(new IOException("the disk is gone")) };
        List<LaunchOutcome> outcomes = [];

        starts.Run([Start("first"), Start("second")], inPlace: false, _ => { }, (_, outcome) => outcomes.Add(outcome), () => { });

        Assert.That(outcomes.Select(outcome => outcome.SessionId is null && outcome.Refusal!.Contains("the disk is gone")),
            Is.EqualTo(new[] { true, true }));
    }

    [Test]
    public void ALaunchThatThrowsInPlace_IsItsOwnCardsRefusal_AndTheRestStillOpen()
    {
        CardStarts starts = new(new BusyLineViewModel());
        CardStart broken = new(Card("first"), null, _ => throw new IOException("the disk is gone"), onTheWindowsThread: true);
        List<string?> refusals = [];

        starts.Run([broken, Start("second")], inPlace: true, _ => { }, (_, outcome) => refusals.Add(outcome.Refusal), () => { });

        Assert.That(refusals, Has.Count.EqualTo(2));
        Assert.That(refusals[0], Does.Contain("the disk is gone"));
        Assert.That(refusals[1], Is.Null);
    }

    [Test]
    public void AStartCountedAtOnce_OpensEveryCardInPlace_BeforeRunReturns()
    {
        int offThread = 0;
        CardStarts starts = new(new BusyLineViewModel())
        {
            OffThread = open =>
            {
                offThread++;

                return Task.FromResult(open());
            },
        };
        List<string> applied = [];
        bool finished = false;

        starts.Run([Start("first"), Start("second")], inPlace: true, _ => { }, (start, _) => applied.Add(start.Workstream.Key), () => finished = true);

        Assert.Multiple(() =>
        {
            Assert.That(offThread, Is.Zero);
            Assert.That(applied, Is.EqualTo(new[] { "first", "second" }));
            Assert.That(finished, Is.True);
        });
    }

    [Test]
    public void AHeadlessCard_OpensWhereItWasAsked_WhileATabOpensOffTheThread()
    {
        List<string> offThread = [];
        CardStarts starts = new(new BusyLineViewModel())
        {
            OffThread = open =>
            {
                LaunchOutcome outcome = open();
                offThread.Add(outcome.SessionId!);

                return Task.FromResult(outcome);
            },
        };

        starts.Run([Start("tab"), Start("headless", onTheWindowsThread: true)], inPlace: false, _ => { }, (_, _) => { }, () => { });

        Assert.That(offThread, Is.EqualTo(new[] { "tab" }));
    }

    [Test]
    public void ACardStillWaitingToOpen_IsNotStartedAgain_ByASecondPress_AndTheSecondPressSaysSo()
    {
        List<TaskCompletionSource<LaunchOutcome>> opening = [];
        CardStarts starts = new(new BusyLineViewModel()) { OffThread = _ => Add(opening) };
        List<string> applied = [];
        List<string> said = [];

        starts.Run([Start("first"), Start("second")], inPlace: false, _ => { }, (start, _) => applied.Add(start.Workstream.Key), () => { });
        starts.Run([Start("second")], inPlace: true, said.Add, (start, _) => applied.Add(start.Workstream.Key), () => { });
        opening[0].SetResult(Opened("first"));
        opening[1].SetResult(Opened("second"));
        starts.Run([Start("second")], inPlace: true, said.Add, (start, _) => applied.Add(start.Workstream.Key), () => { });

        Assert.Multiple(() =>
        {
            Assert.That(said, Is.EqualTo(new[] { "second is already starting." }));
            Assert.That(applied, Is.EqualTo(new[] { "first", "second", "second" }));
        });
    }

    private static Task<LaunchOutcome> Add(List<TaskCompletionSource<LaunchOutcome>> opening)
    {
        TaskCompletionSource<LaunchOutcome> one = new();
        opening.Add(one);

        return one.Task;
    }

    private static CardStart Start(string key, bool onTheWindowsThread = false) => new(Card(key), null, _ => Opened(key), onTheWindowsThread);

    private static LaunchOutcome Opened(string key) => new(key, null, null);

    private static Workstream Card(string key) =>
        new(key, key, "#208DD7", false, @"C:\work\" + key, [], "Carry on.", 0, "New", false, false, false, null, [], null, DateTimeOffset.UnixEpoch);
}
