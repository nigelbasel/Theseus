using Theseus.App.Services;
using Theseus.App.ViewModels;
using Theseus.Model.Domain;
using Theseus.Model.Projects;
using Theseus.Model.Projects.UseCases;
using Theseus.Model.Worktrees;

namespace Theseus.Tests.Checks;

/// <summary>
/// The checks run off the window's thread and reach the cards only through it, queued, so a background thread never
/// waits on the window; a pass that cannot go on leaves no scratch worktree behind.
/// </summary>
[TestFixture]
public class StepChecksTests
{
    private string _records = string.Empty;
    private StepCheckRecordBook _book = null!;
    private RecordingScratch _scratch = null!;
    private RecordingLog _log = null!;
    private QueuedWindow _window = null!;
    private int _refreshes;
    private RefreshBatch _batch = null!;

    [SetUp]
    public void SetUp()
    {
        _records = Path.Combine(Path.GetTempPath(), $"theseus-step-checks-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_records);
        _book = new StepCheckRecordBook();
        _scratch = new RecordingScratch();
        _log = new RecordingLog();
        _window = new QueuedWindow();
        _refreshes = 0;
        _batch = new RefreshBatch(() => _refreshes++);
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_records, recursive: true);

    [Test]
    public void TheCards_AreTouchedOnlyOnTheWindowsThread()
    {
        WindowOnlyCards cards = new WindowOnlyCards(_window);

        Checks(cards).Asked("builder", onlyIfNeverChecked: false).Wait();

        Assert.Multiple(() =>
        {
            Assert.That(cards.Calls, Is.GreaterThan(0));
            Assert.That(cards.CalledOffTheWindow, Is.False);
            Assert.That(_log.Failures, Is.Empty);
        });
    }

    [Test]
    public void TheScratchWorktree_IsOnTheBusyLine_WhileItIsMade()
    {
        BusyLineViewModel busy = new BusyLineViewModel();
        List<string> said = [];
        StepChecks checks = Checks(new WindowOnlyCards(_window));
        checks.Busy = what =>
        {
            said.Add(what);

            return busy.Begin(what);
        };

        checks.Asked("builder", onlyIfNeverChecked: false).Wait();

        Assert.That(said, Is.EqualTo(new[] { "Making the scratch worktree for Login's tests…" }));
        Assert.That(() => busy.IsBusy, Is.False.After(5000, 20));
    }

    [Test]
    public void AStartThatCannotGoOn_IsLogged_AndLeavesNoScratchWorktree()
    {
        Checks(new FailingCards(new InvalidOperationException("Review: Login could not be planned."))).Asked("builder", onlyIfNeverChecked: false).Wait();

        Assert.Multiple(() =>
        {
            Assert.That(_log.Failures, Has.Count.EqualTo(1));
            Assert.That(_scratch.Made, Is.EqualTo(new[] { "builder" }));
            Assert.That(_scratch.Removed, Is.EqualTo(new[] { "builder" }));
        });
    }

    [Test]
    public void AStartThatCannotGoOn_LeavesThePassStalled_SayingWhy()
    {
        Checks(new FailingCards(new InvalidOperationException("Review: Login could not be planned."))).Asked("builder", onlyIfNeverChecked: false).Wait();

        Assert.That(_book.Of(_records).Read().StalledBecause, Is.EqualTo("Review: Login could not be planned."));
    }

    [Test]
    public void AnUnexpectedFailure_IsLoggedToo_RatherThanLostWithItsTask()
    {
        Checks(new FailingCards(new ArgumentException("A brief is required."))).Asked("builder", onlyIfNeverChecked: false).Wait();

        Assert.That(_log.Failures.Select(failure => failure.Message), Is.EqualTo(new[] { "A brief is required." }));
    }

    [Test]
    public void TheCards_AreMadeInTheStepsOwnWorktree()
    {
        WindowOnlyCards cards = new WindowOnlyCards(_window);

        Checks(cards).Asked("builder", onlyIfNeverChecked: false).Wait();

        Assert.That(cards.Folders, Is.EqualTo(new[] { @"C:\work\login\app", @"C:\work\login\app" }));
    }

    [Test]
    public void AStepWithNoWorktreeOfItsOwn_GetsNoScratchWorktree_AndIsStillChecked()
    {
        WindowOnlyCards cards = new WindowOnlyCards(_window);

        Checks(cards, code: null).Asked("builder", onlyIfNeverChecked: false).Wait();

        Assert.Multiple(() =>
        {
            Assert.That(_scratch.Made, Is.Empty);
            Assert.That(cards.Scratches, Has.All.Empty);
            Assert.That(cards.Started, Is.EqualTo(new[] { "review", "tests" }));
        });
    }

    [TestCase(false)]
    [TestCase(true)]
    public void WithNoScratchWorktree_TheReviewStarts_TheTestsDoNot_AndThePassIsStalledWithWhy(bool isHeldOpen)
    {
        WindowOnlyCards cards = new WindowOnlyCards(_window);
        _scratch.CannotMake = isHeldOpen ? null : "the disk is full";
        _scratch.CannotRemove = isHeldOpen ? new IOException("the disk is full") : null;

        Checks(cards).Asked("builder", onlyIfNeverChecked: false).Wait();

        Assert.Multiple(() =>
        {
            Assert.That(cards.Started, Is.EqualTo(new[] { "review" }));
            Assert.That(_book.Of(_records).Read().StalledBecause, Does.Contain("scratch worktree could not be made: the disk is full"));
        });
    }

    [Test]
    public void WhileTheLastPassesTestsStillRun_TheirScratchWorktreeIsLeft_AndTheNextPassWaits()
    {
        bool isTesting = true;
        FinishAPass();
        _scratch.IsThere = true;
        StepChecks checks = Checks(new WindowOnlyCards(_window));
        checks.IsBeingChecked = (_, role) => role == WorkstreamRole.Tester && isTesting;

        checks.PassFinished("builder").Wait();
        checks.Asked("builder", onlyIfNeverChecked: false).Wait();

        Assert.That(_scratch.Removed, Is.Empty);
        Assert.That(_scratch.Made, Is.Empty, "nor is it made again under them");
        Assert.That(_book.Of(_records).Read().StalledBecause, Does.Contain("still closing"));

        isTesting = false;
        checks.Asked("builder", onlyIfNeverChecked: false).Wait();

        Assert.That(_scratch.Made, Is.EqualTo(new[] { "builder" }), "started again, the pass gets a copy of its own");
    }

    [Test]
    public void AScratchWorktreeLeftByTestsStillRunning_IsRemovedByTheLookAfterTheyEnd()
    {
        bool isTesting = true;
        FinishAPass();
        _scratch.IsThere = true;
        StepChecks checks = Checks(new WindowOnlyCards(_window));
        checks.IsBeingChecked = (_, role) => role == WorkstreamRole.Tester && isTesting;
        checks.PassFinished("builder").Wait();
        isTesting = false;

        checks.CloseIfFinished("builder").Wait();

        Assert.That(_scratch.Removed, Is.EqualTo(new[] { "builder" }));
    }

    [Test]
    public void TestsThatEndWhileTheirPassIsResumed_AreNotStartedInTheirOldCopy()
    {
        _book.Of(_records).Begin();
        WindowOnlyCards cards = new WindowOnlyCards(_window);
        StepChecks checks = Checks(cards);
        int looks = 0;
        checks.IsBeingChecked = (_, role) => role == WorkstreamRole.Tester && looks++ == 0;

        checks.Asked("builder", onlyIfNeverChecked: false).Wait();

        Assert.That(cards.Started, Is.EqualTo(new[] { "review" }));
        Assert.That(_book.Of(_records).Read().StalledBecause, Does.Contain("still closing"));
    }

    [Test]
    public void AReport_MakesNoCopyForAPassThatStalled()
    {
        _book.Of(_records).Begin();
        _book.Of(_records).Stall("its tests card could not be started");

        Checks(new WindowOnlyCards(_window)).Asked("builder", onlyIfNeverChecked: true).Wait();

        Assert.That(_scratch.Made, Is.Empty);
    }

    [Test]
    public void AStepHeldWhileItsCopyWasMade_IsNotChecked()
    {
        WindowOnlyCards cards = new WindowOnlyCards(_window);
        Checks(cards, hold: () => _scratch.Made.Count > 0 ? "Login is paused by you." : null).Asked("builder", onlyIfNeverChecked: false).Wait();

        Assert.That(cards.Started, Is.Empty);
        Assert.That(_book.Of(_records).Read().HasAny, Is.False);
        Assert.That(_scratch.Removed, Is.EqualTo(new[] { "builder" }));
    }

    [Test]
    public void TheArchiveOpenedWhileItsCopyIsMade_LosesNoPass_ThoughItsCardIsOutOfSight()
    {
        WindowOnlyCards cards = new WindowOnlyCards(_window);
        StepChecks checks = Checks(cards, hold: () => _scratch.Made.Count > 0 ? "builder is not on the board." : null);
        checks.IsArchiveShown = () => _scratch.Made.Count > 0;

        checks.Asked("builder", onlyIfNeverChecked: false).Wait();

        Assert.That(cards.Started, Is.EqualTo(new[] { "review", "tests" }));
    }

    [TestCase(false, 1)]
    [TestCase(true, 0)]
    public void APassResumed_HasItsCopyMadeAfresh_SinceItMayBeAtAnotherCommit_UnlessItsTestsStillRun(bool isTesting, int made)
    {
        _book.Of(_records).Begin();
        _scratch.IsThere = true;
        StepChecks checks = Checks(new WindowOnlyCards(_window));
        checks.IsBeingChecked = (_, role) => role == WorkstreamRole.Tester && isTesting;

        checks.Asked("builder", onlyIfNeverChecked: false).Wait();

        Assert.That(_scratch.Made, Has.Count.EqualTo(made));
    }

    [Test]
    public void AFinishedPass_RemovesItsScratchWorktree()
    {
        FinishAPass();

        Checks(new WindowOnlyCards(_window)).PassFinished("builder").Wait();

        Assert.That(_scratch.Removed, Is.EqualTo(new[] { "builder" }));
    }

    [Test]
    public void APassThatEndsAsTheNextIsAskedFor_IsToldFirst_AndTheNextOneIsNotBegunOnTheSameWork()
    {
        FinishAPass();
        TellingCards cards = new TellingCards();
        StepChecks checks = Checks(cards);

        checks.Asked("builder", onlyIfNeverChecked: false).Wait();
        checks.PassFinished("builder").Wait();

        Assert.Multiple(() =>
        {
            Assert.That(cards.Told, Has.Count.EqualTo(1), "once, whichever came first");
            Assert.That(cards.Told.Single(), Does.Contain("Name the class for what it does."));
            Assert.That(_book.Of(_records).Read().IsUnderway, Is.False);
        });
    }

    [Test]
    public void AScratchWorktreeThatCannotBeRemoved_DoesNotKeepTheStepFromBeingTold()
    {
        FinishAPass();
        TellingCards cards = new TellingCards();
        _scratch.CannotRemove = new UnauthorizedAccessException("A file is held.");

        Checks(cards).PassFinished("builder").Wait();

        Assert.That(cards.Told, Has.Count.EqualTo(1));
        Assert.That(_log.Failures, Has.Count.EqualTo(1));
    }

    [Test]
    public void WhileTheArchiveIsShown_AResultIsKept_AndToldOnceTheBoardIsBack()
    {
        FinishAPass();
        TellingCards cards = new TellingCards();
        bool isArchiveShown = true;
        StepChecks checks = Checks(cards);
        checks.IsArchiveShown = () => isArchiveShown;

        checks.PassFinished("builder").Wait();
        checks.Asked("builder", onlyIfNeverChecked: false).Wait();
        checks.CloseIfFinished("builder").Wait();

        Assert.That(cards.Told, Is.Empty);
        Assert.That(_book.Of(_records).Read().IsUntold, Is.True);

        isArchiveShown = false;
        checks.CloseIfFinished("builder").Wait();

        Assert.That(cards.Told.Single(), Does.Contain("Name the class for what it does."));
    }

    [Test]
    public void WhileTheArchiveIsShown_APassUnderWay_IsNotClosed()
    {
        _book.Of(_records).Begin();
        StepChecks checks = Checks(new TellingCards());
        checks.FinishedOf = _ => new FinishedStep("its work has landed in main", true);
        checks.IsArchiveShown = () => true;

        checks.CloseIfFinished("builder").Wait();

        Assert.That(_book.Of(_records).Read().IsUnderway, Is.True);
        Assert.That(checks.IsFinished("builder"), Is.False);
    }

    [Test]
    public void AResultThatCannotBeTold_IsTriedAgainByTheLook_ButNotForEver()
    {
        FinishAPass();
        StepChecks checks = Checks(new TellingCards { CannotTell = new InvalidOperationException("The session would not start.") });

        for (int look = 0; look < 10; look++)
        {
            checks.CloseIfFinished("builder").Wait();
        }

        Assert.That(_log.Failures, Has.Count.EqualTo(3));
        Assert.That(_book.Of(_records).Read().IsUntold, Is.True);
    }

    [Test]
    public void AReportedStep_WhoseResultCannotBeTold_HasItsChecksClosed_SoItsReportReachesTheOwner()
    {
        FinishAPass();
        StepChecks checks = Checks(new TellingCards { CannotTell = new InvalidOperationException("The session would not start.") });
        checks.FinishedOf = _ => new FinishedStep("it has reported back", false) { ReportedUtc = DateTimeOffset.UnixEpoch.AddMinutes(1) };

        for (int look = 0; look < 4; look++)
        {
            checks.CloseIfFinished("builder").Wait();
        }

        Assert.That(_book.Of(_records).Read().ClosedBecause, Is.EqualTo("it has reported back"));
    }

    [Test]
    public void AStepThatGaveUp_HasItsCommitsSinceCounted_AndTheBoardIsReadAgainOnlyWhenTheyChange()
    {
        for (int pass = 1; pass <= CheckHistory.PassLimit; pass++)
        {
            FinishAPass();
        }

        int commits = 0;
        StepChecks checks = Checks(new TellingCards());
        checks.CommitsSinceOf = (_, commit) => commit == "abc" ? commits : null;

        checks.PassFinished("builder").Wait();
        Assert.That((checks.CommitsSinceLastPass("builder"), _refreshes), Is.EqualTo(((int?)0, 0)), "the pause it counts for reads the board itself");

        checks.CloseIfFinished("builder").Wait();
        Assert.That(_refreshes, Is.Zero);

        commits = 2;
        checks.CloseIfFinished("builder").Wait();
        Assert.That((checks.CommitsSinceLastPass("builder"), _refreshes), Is.EqualTo(((int?)2, 1)));
    }

    private void FinishAPass()
    {
        StepCheckRecords records = _book.Of(_records);
        records.Begin();
        records.Review(new ReviewHalf("r", "abc", [new CheckFinding("1.1", FindingKind.Naming, "Name the class for what it does.")], [], string.Empty, DateTimeOffset.UnixEpoch));
        records.Tests(new TestsHalf("t", "abc", 10, 0, string.Empty, [], DateTimeOffset.UnixEpoch));
    }

    [TestCase(false, true)]
    [TestCase(true, false)]
    public void TheLook_ClosesALandedStepsStalledPass_AndLeavesARunningOne(bool isRunning, bool isClosed)
    {
        _book.Of(_records).Begin();
        StepChecks checks = Checks(new WindowOnlyCards(_window));
        checks.FinishedOf = _ => new FinishedStep("its work has landed in main", true);
        checks.IsBeingChecked = (_, _) => isRunning;

        checks.CloseFinished(["builder", "another card"]).Wait();

        Assert.Multiple(() =>
        {
            Assert.That(_log.Failures, Is.Empty);
            Assert.That(_book.Of(_records).Read().ClosedBecause is not null, Is.EqualTo(isClosed));
            Assert.That(_scratch.Removed, Has.Count.EqualTo(isClosed ? 1 : 0));
            Assert.That(checks.IsFinished("builder"), Is.True, "so no banner shows meanwhile");
            Assert.That(_refreshes, Is.EqualTo(1));
        });
    }

    [Test]
    public void TheLook_LeavesAStepStillAtWork()
    {
        _book.Of(_records).Begin();
        StepChecks checks = Checks(new WindowOnlyCards(_window));
        checks.FinishedOf = _ => null;

        checks.CloseFinished(["builder"]).Wait();

        Assert.That((_book.Of(_records).Read().IsUnderway, checks.IsFinished("builder")), Is.EqualTo((true, false)));
    }

    [Test]
    public void APassThatEndsOnLandedWork_ClosesTheChecks_AndPausesNothing()
    {
        FinishAPass();
        StepChecks checks = Checks(new WindowOnlyCards(_window));
        checks.FinishedOf = _ => new FinishedStep("its work has landed in main", true);

        checks.PassFinished("builder").Wait();

        Assert.That(_book.Of(_records).Read().ClosedBecause, Is.EqualTo("its work has landed in main"));
    }

    [Test]
    public void LeftoverScratchWorktrees_GoUnlessTheirPassIsUnderway()
    {
        _book.Of(_records).Begin();
        RecordingScratch retired = new RecordingScratch();

        Checks(new WindowOnlyCards(_window)).RemoveEndedScratch(retired).Wait();

        Assert.Multiple(() =>
        {
            Assert.That(_scratch.Kept("builder"), Is.True, "its pass is under way");
            Assert.That(_scratch.Kept("ended"), Is.False);
            Assert.That(retired.Kept("anything"), Is.False);
        });
    }

    [Test]
    public void OnePassStarted_ReadsTheBoardOnce_HoweverManyCardsItMakesAndStarts()
    {
        Checks(new RefreshingCards(_batch)).Asked("builder", onlyIfNeverChecked: false).Wait();

        Assert.Multiple(() =>
        {
            Assert.That(_log.Failures, Is.Empty);
            Assert.That(_refreshes, Is.EqualTo(1));
        });
    }

    [Test]
    public void AHeldCard_IsNotStarted_AndTheLogSaysWhatHoldsIt()
    {
        WindowOnlyCards cards = new WindowOnlyCards(_window);

        Checks(cards, hold: () => "Bug fixing is stopped: let it run by starting it, then try again.").Asked("builder", onlyIfNeverChecked: false).Wait();

        Assert.Multiple(() =>
        {
            Assert.That(cards.Calls, Is.Zero);
            Assert.That(_log.Said, Is.EqualTo(new[] { "not started: Bug fixing is stopped: let it run by starting it, then try again." }));
        });
    }

    [TestCase(LeadChecksChoice.RunAgain)]
    [TestCase(LeadChecksChoice.SendBack)]
    public void TheLeadsChoice_IsRefused_AndChangesNothing_WhileSomethingElseHoldsTheCard(LeadChecksChoice choice)
    {
        StepCheckRecords records = _book.Of(_records);

        for (int pass = 1; pass <= CheckHistory.PassLimit; pass++)
        {
            records.Begin();
            records.Review(new ReviewHalf("r", "abc", [new CheckFinding($"{pass}.1", FindingKind.Naming, "Name it.")], [], string.Empty, DateTimeOffset.UnixEpoch));
            records.Tests(new TestsHalf("t", "abc", 10, 0, string.Empty, [], DateTimeOffset.UnixEpoch));
        }

        records.Told();
        records.HandToLead();
        StepChecks checks = Checks(new WindowOnlyCards(_window));
        checks.LeadHoldOf = (_, _) => "Bug fixing is stopped: let it run by starting it, then try again.";

        Theseus.Model.Mcp.ProjectToolOutcome outcome = checks.LeadSettles("lead", "builder", choice, "Rename it.", string.Empty).Result;

        Assert.Multiple(() =>
        {
            Assert.That(outcome.IsError, Is.True);
            Assert.That(outcome.Text, Does.Contain("Bug fixing is stopped"));
            Assert.That(records.Read().IsWithLead, Is.True, "the step still waits on the lead");
        });
    }

    private StepChecks Checks(ICheckCards cards, string? code = @"C:\work\login\app", Func<string?>? hold = null) =>
        new(key => key == "builder" ? new CheckStepFacts("builder", "Login", "login", _records, "main", string.Empty, DateTimeOffset.UnixEpoch) : null,
            _ => hold?.Invoke(), _ => string.Empty, _book, cards, _ => code, _scratch, _log, _window, _batch, () => "The coding rules.")
        {
            ClosingPatience = TimeSpan.Zero,
        };

    private sealed class QueuedWindow : IWindowThread
    {
        private readonly object _gate = new();

        public bool Inside { get; private set; }

        public Task<T> Run<T>(Func<T> work) => Task.Run(() =>
        {
            lock (_gate)
            {
                Inside = true;

                try
                {
                    return work();
                }
                finally
                {
                    Inside = false;
                }
            }
        });
    }

    private sealed class WindowOnlyCards(QueuedWindow window) : ICheckCards
    {
        public int Calls { get; private set; }

        public bool CalledOffTheWindow { get; private set; }

        public List<string> Folders { get; } = [];

        public List<string> Scratches { get; } = [];

        public List<string> Started { get; } = [];

        public string CardFor(CheckStepFacts step, WorkstreamRole role, IReadOnlyList<string> reach, string brief)
        {
            Folders.Add(step.Worktree);
            Scratches.Add(step.Scratch);

            return Called(role == WorkstreamRole.Reviewer ? "review" : "tests");
        }

        public bool IsRunning(string key)
        {
            Called(key);

            return false;
        }

        public string? Start(string key, string brief)
        {
            Started.Add(key);
            Called(key);

            return null;
        }

        public bool Tell(string builder, string text, bool start)
        {
            Called(builder);

            return true;
        }

        public bool TellLead(string builder, string text) => true;

        public string? LeadOf(string builder) => "lead";

        public void LiftPause(string builder)
        {
        }

        public void Pause(string builder, string reason) => Called(builder);

        private string Called(string key)
        {
            Calls++;
            CalledOffTheWindow |= !window.Inside;

            return key;
        }
    }

    // As the board's cards do: a refresh for each card made and each card started.
    private sealed class RefreshingCards(RefreshBatch batch) : ICheckCards
    {
        public string CardFor(CheckStepFacts step, WorkstreamRole role, IReadOnlyList<string> reach, string brief)
        {
            batch.Request();

            return role == WorkstreamRole.Reviewer ? "review" : "tests";
        }

        public bool IsRunning(string key) => false;

        public string? Start(string key, string brief)
        {
            batch.Request();

            return null;
        }

        public bool Tell(string builder, string text, bool start)
        {
            batch.Request();

            return true;
        }

        public bool TellLead(string builder, string text) => true;

        public string? LeadOf(string builder) => "lead";

        public void LiftPause(string builder)
        {
        }

        public void Pause(string builder, string reason) => batch.Request();
    }

    private sealed class TellingCards : ICheckCards
    {
        public List<string> Told { get; } = [];

        public string CardFor(CheckStepFacts step, WorkstreamRole role, IReadOnlyList<string> reach, string brief) => role.ToString();

        public bool IsRunning(string key) => false;

        public string? Start(string key, string brief) => null;

        public Exception? CannotTell { get; init; }

        public bool Tell(string builder, string text, bool start)
        {
            if (CannotTell is { } why)
            {
                throw why;
            }

            Told.Add(text);

            return true;
        }

        public bool TellLead(string builder, string text) => true;

        public string? LeadOf(string builder) => "lead";

        public void LiftPause(string builder)
        {
        }

        public void Pause(string builder, string reason)
        {
        }
    }

    private sealed class FailingCards(Exception failure) : ICheckCards
    {
        public string CardFor(CheckStepFacts step, WorkstreamRole role, IReadOnlyList<string> reach, string brief) => throw failure;

        public bool IsRunning(string key) => false;

        public string? Start(string key, string brief) => null;

        public bool Tell(string builder, string text, bool start) => true;

        public bool TellLead(string builder, string text) => true;

        public string? LeadOf(string builder) => "lead";

        public void LiftPause(string builder)
        {
        }

        public void Pause(string builder, string reason)
        {
        }
    }

    private sealed class RecordingScratch : IScratchWorktrees
    {
        private readonly HashSet<string> _there = ["builder", "ended", "anything"];

        public List<string> Made { get; } = [];

        public List<string> Removed { get; } = [];

        public bool Kept(string builder) => _there.Contains(builder);

        public string FolderOf(string builder) => $@"C:\scratch\{builder}";

        public bool IsThere { get; set; }

        public bool Exists(string builder) => IsThere;

        public string? CannotMake { get; set; }

        public string? Make(string builder, string code)
        {
            if (CannotRemove is { } why)
            {
                throw why;
            }

            Made.Add(builder);

            return CannotMake;
        }

        public Exception? CannotRemove { get; set; }

        public void Remove(string builder)
        {
            if (CannotRemove is { } why)
            {
                throw why;
            }

            Removed.Add(builder);
            _there.Remove(builder);
        }

        public void RemoveAllBut(Func<string, bool> keep) => _there.RemoveWhere(builder => !keep(builder));
    }

    private sealed class RecordingLog : ICheckLog
    {
        public List<string> Said { get; } = [];

        public List<Exception> Failures { get; } = [];

        public void Did(string builder, string what) => Said.Add(what);

        public void Failed(string builder, Exception exception) => Failures.Add(exception);
    }
}
