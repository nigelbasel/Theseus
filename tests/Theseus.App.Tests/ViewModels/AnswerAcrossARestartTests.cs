using Theseus.App.ViewModels;
using Theseus.Model.Projects;
using Theseus.Model.Sessions;
using Theseus.Model.Stopping;

namespace Theseus.Tests.ViewModels;

/// <summary>An owner's answer a start carried, when Theseus restarts before anything says whether the session read it.</summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
public sealed class AnswerAcrossARestartTests
{
    private const string Card = "ledger-export";
    private const string Session = "a1b2c3d4-0000-4000-8000-0000000000aa";
    private const string Answer = "The user answered on the board: use the second folder.";
    private static readonly DateTimeOffset Started = new(2026, 12, 19, 9, 0, 0, TimeSpan.Zero);

    private ShellFixture _before = null!;
    private ShellFixture? _after;

    [SetUp]
    public void SetUp()
    {
        _before = new ShellFixture(Started);
        _before.Card(Card, resumes: Session);
        _before.Shell.Refresh();
        _before.Stores.Tells.Write(new PendingStopRequest(Session, Card, Card, Answer, Started, Started.AddDays(7)));
        _before.Shell.StartCardCommand.Execute(_before.Shell.Board.Card(Card));
        Assert.That(Waiting(_before), Is.Null, "the start took it");
    }

    [TearDown]
    public void TearDown()
    {
        _after?.Dispose();
        _before.Dispose();
    }

    [Test]
    public void AStartThatCameToNothing_PutsItBack_ForTheNextStart()
    {
        ShellFixture after = Restarted(Started.AddMinutes(10));
        after.Shell.Refresh();
        Assert.That(Waiting(after), Is.EqualTo(Answer));
        string? told = null;
        after.Launcher.BranchRulesFor = opened =>
        {
            told = opened.StartInstruction;

            return null;
        };

        after.Shell.StartCardCommand.Execute(after.Shell.Board.Card(Card));

        Assert.That(told, Does.Contain(Answer));
        Assert.That(Waiting(after), Is.Null, "the next start took it");
    }

    [Test]
    public void AStartMadeBeforeThatIsKnown_CarriesIt()
    {
        ShellFixture after = Restarted(Started.AddMinutes(1));
        after.Shell.Refresh();
        Assert.That(Waiting(after), Is.Null, "its session may still be opening");
        string? told = null;
        after.Launcher.BranchRulesFor = opened =>
        {
            told = opened.StartInstruction;

            return null;
        };

        after.Shell.StartCardCommand.Execute(after.Shell.Board.Card(Card));

        Assert.That(told, Does.Contain(Answer));
    }

    [Test]
    public void ASessionStillRunning_HasReadIt()
    {
        ShellFixture after = Restarted(Started.AddMinutes(10));
        string session = after.Plans.TryRead(Card)!.ResumeSessionId!;
        after.Live(session, "busy", Started);
        after.Shell.Refresh();
        after.Gone(session);

        after.Shell.Refresh();

        Assert.That(Waiting(after), Is.Null);
    }

    [Test]
    public void ASessionSeenRunningForLongerThanAStartTakes_HasReadIt_BeforeTheRestart()
    {
        string session = _before.Plans.TryRead(Card)!.ResumeSessionId!;
        _before.Live(session, "busy", Started);
        _before.Clock.UtcNow = Started.AddMinutes(5);
        _before.Shell.Refresh();

        ShellFixture after = Restarted(Started.AddMinutes(10));
        after.Shell.Refresh();

        Assert.That(Waiting(after), Is.Null);
    }

    [TestCase(1, Answer, TestName = "ASessionThatWroteNothingMoreSoonAfterItsStart_MayNotHaveReadIt")]
    [TestCase(30, null, TestName = "ASessionThatWentOnWriting_HasReadIt_ThoughItEndedWhileTheseusWasClosed")]
    public void WhatTheTranscriptSays(int minutes, string? waiting)
    {
        SessionTells tells = new(_before.Stores.Tells, _before.Stores.OwnerEvents);
        string path = Path.Combine(_before.Folders.Data, "kept.json");
        new CarriedAnswerStore(path).Keep(Card, new CarriedAnswer(Card, Answer, Session, Started));
        CarriedAnswers after = new(tells, new CarriedAnswerStore(path), _before.Stores.Questions, [], _ => Started.AddMinutes(minutes), (_, _) => { },
            new ResumePoint(_before.Plans), () => Started.AddHours(2));

        after.Recheck(_before.Shell.Board.Card(Card)!.Workstream with { LastSessionId = Session }, liveSince: null);

        Assert.That(_before.Stores.Tells.Waiting(Session)?.Text, Is.EqualTo(waiting));
        Assert.That(new CarriedAnswerStore(path).Of(Card), Is.Null);
    }

    private ShellFixture Restarted(DateTimeOffset at)
    {
        string root = Directory.GetParent(_before.Folders.Data)!.FullName;
        Directory.CreateDirectory(Path.Combine(root, "projects"));

        return _after = new ShellFixture(at, root);
    }

    private static string? Waiting(ShellFixture fixture) =>
        fixture.Stores.Tells.Waiting(fixture.Plans.TryRead(Card)!.ResumeSessionId!)?.Text;
}
