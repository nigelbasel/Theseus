using System.Diagnostics;
using Theseus.App.Services;
using Theseus.App.ViewModels;
using Theseus.Infrastructure.Platform.Git;
using Theseus.Model.Domain;
using Theseus.Model.Launching;
using Theseus.Model.Links;
using Theseus.Model.Projects;
using Theseus.Model.Settings;
using Theseus.Tests.Projects;
using Theseus.Tests.ViewModels;
using Theseus.Tests.Worktrees;

namespace Theseus.Tests.Checks;

/// <summary>
/// Where a pass's Tests card works, through the real board, launcher and git: in a copy of the step's worktree, so the
/// builder's own builds never find a file held open by it.
/// </summary>
[TestFixture]
public class TestsCardFolderTests
{
    private const string Project = "a-project";

    private static readonly DateTimeOffset Nine = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

    private readonly Lock _reading = new();
    private bool _isOver;
    private ScratchRepos _repos = null!;
    private ShellFixture _fixture = null!;
    private TestProjectsFolder _projects = null!;
    private ScratchWorktree _scratch = null!;
    private Log _log = null!;
    private LinkBook _links = null!;
    private string _worktree = string.Empty;
    private string _otherWorktree = string.Empty;

    [SetUp]
    public void SetUp()
    {
        _isOver = false;
        _repos = new ScratchRepos();
        string clone = _repos.Repo("a-repo");
        _worktree = Path.Combine(_repos.Worktrees, "step", "a-repo");
        _repos.Must(clone, "worktree", "add", "-b", "owner/step", _worktree);
        _otherWorktree = Path.Combine(_repos.Worktrees, "step", "b-repo");
        _repos.Must(_repos.Repo("b-repo"), "worktree", "add", "-b", "owner/step", _otherWorktree);
        _scratch = new ScratchWorktree(_repos.Git, new ScratchFolders(Path.Combine(_repos.Root, "Theseus-scratch")));
        _log = new Log();

        _fixture = new ShellFixture(Nine);
        _projects = TestProjectsFolder.Create();
        _projects.Write($"{Project}/{ProjectFile.FileName}", TestProjectsFolder.ProjectText("A project", body: TestProjectsFolder.OneObjective("step").Replace("A workstream", "step", StringComparison.Ordinal)));
        _fixture.Settings.Settings = _fixture.Settings.Settings with
        {
            ProjectsFolder = _projects.Folder, ClonesFolder = _repos.Clones, WorktreesFolder = _repos.Worktrees,
        };
        _fixture.Card("step");
        _fixture.Plans.Update("step", plan => plan with { AddDirs = [_worktree, _otherWorktree] });
        _links = new LinkBook(new LinkStateStore(Path.Combine(_fixture.Folders.Data, "links.json")), _fixture.Clock);
        _fixture.Shell.Chains = new ChainsViewModel(_links, () => [.. _fixture.Shell.Board.Cards], () => "briefs", _fixture.Shell.Refresh, _ => { });
        _fixture.Shell.ReadOffThread = ReadUnlessOver;
        _fixture.Shell.Reconcile.Run();

        Assert.That(SpinWait.SpinUntil(() =>
        {
            _fixture.Dispatcher.RunAll();

            return _fixture.Shell.Board.Card("step")?.Workstream.Project == Project;
        }, TimeSpan.FromSeconds(10)), Is.True, "the step was never placed in the project");
    }

    [TearDown]
    public void TearDown()
    {
        lock (_reading)
        {
            _isOver = true;
        }

        _fixture.Dispose();
        _projects.Dispose();
        _repos.Dispose();
    }

    // A refresh still going on in the background must not read the folders once they are being removed.
    private Task<Action> ReadUnlessOver(BusyScope shown, Func<Action> read)
    {
        lock (_reading)
        {
            return _isOver ? new TaskCompletionSource<Action>().Task : Task.FromResult(read());
        }
    }

    [Test]
    public void APassesTests_RunInTheirCopy_AndHoldNoFileOfTheStepsWorktreeOpen()
    {
        MakeItsCardInAnEarlierPass();

        Checks().Asked("step", onlyIfNeverChecked: false).Wait();

        Workstream tests = Card(WorkstreamRole.Tester);
        Assert.That(_log.Failures, Is.Empty);
        string startedIn = _fixture.Runs.Single(run => run.WorkstreamKey == tests.Key).WorkingDirectory;

        using Process build = BuildIn(startedIn);

        try
        {
            Assert.Multiple(() =>
            {
                Assert.That(startedIn, Is.EqualTo(_scratch.FolderOf("step")));
                Assert.That(Head(startedIn), Is.EqualTo(Head(_worktree)), "it tests the step's commit");
                Assert.That(tests.AddDirectories, Is.EqualTo(new[] { Records }), "nor is a worktree of the step's put back when it starts");
                Assert.That(Card(WorkstreamRole.Reviewer).WorkingDirectory, Is.EqualTo(_worktree), "the review builds nothing");
                Assert.That(() => Directory.Move(Path.Combine(_repos.Worktrees, "step"), Path.Combine(_repos.Worktrees, "moved")), Throws.Nothing, "Windows moves no folder with a file open in it");
            });
        }
        finally
        {
            build.Kill(entireProcessTree: true);
            build.WaitForExit();
        }
    }

    private string Records => Path.Combine(_projects.Home(Project), "work", "step");

    [Test]
    public void CardsWhoseTabsAreStillOpening_AreStarting_SoThePassGoesOn_AndTheCopyIsKept()
    {
        CheckStepFacts step = _fixture.Shell.CheckStepOf(_fixture.Shell.Board.Card("step")!.Workstream)!;

        foreach (WorkstreamRole role in new[] { WorkstreamRole.Reviewer, WorkstreamRole.Tester })
        {
            string key = _fixture.Shell.CheckCards.CardFor(step with { Worktree = _worktree, Scratch = _scratch.FolderOf("step") }, role, [], "Last pass.");
            _fixture.Shell.RunInTabCommand.Execute(_fixture.Shell.Board.Card(key));
        }

        TaskCompletionSource opening = new TaskCompletionSource();
        _fixture.Shell.CardStarts.OffThread = async (_, open) =>
        {
            await opening.Task;

            return open();
        };

        Checks().Asked("step", onlyIfNeverChecked: false).Wait();

        Assert.That(_fixture.Runs, Is.Empty, "no tab has opened yet");
        Assert.That(_log.Failures, Is.Empty);
        Assert.That(_fixture.Shell.CheckRecords.Of(Records).Read().StalledBecause, Is.Null);
        Assert.That(_scratch.Exists("step"), Is.True);
        Assert.That(_fixture.Shell.PieceCardOf(_fixture.Shell.Board.Card(Card(WorkstreamRole.Tester).Key)!).IsStarting, Is.True, "nor does its box say it is not running");

        opening.SetResult();

        Assert.That(() => _fixture.Runs.Count, Is.EqualTo(2).After(5000, 20));
    }

    [Test]
    public void StartedByHandBetweenPasses_ItSaysItsCopyIsMadeAsAPassStarts()
    {
        CheckStepFacts step = _fixture.Shell.CheckStepOf(_fixture.Shell.Board.Card("step")!.Workstream)!;
        string key = _fixture.Shell.CheckCards.CardFor(step with { Worktree = _worktree, Scratch = _scratch.FolderOf("step") }, WorkstreamRole.Tester, [], "Test it.");

        _fixture.Shell.CheckCards.Start(key, "Test it.");

        Assert.That(_fixture.Shell.Board.Card(key)!.Run.StartFailure, Does.Contain("works in a copy of its step's code"));
        Assert.That(_fixture.Runs, Is.Empty);
    }

    [Test]
    public void ARefusedStart_StallsThePassForItsOwnReason_NeverAnEarlierRefusals()
    {
        MakeItsCardInAnEarlierPass();
        string key = Card(WorkstreamRole.Tester).Key;
        BoardCheckCards cards = _fixture.Shell.CheckCards;
        _fixture.Plans.Update(key, plan => plan with { Cwd = _scratch.FolderOf("step") });
        _fixture.Shell.Refresh();

        Assert.That(cards.Start(key, "Test it."), Does.Contain("works in a copy of its step's code"));

        _fixture.Processes.Takes = () => throw new InvalidOperationException("Access is denied");
        Checks().Asked("step", onlyIfNeverChecked: false).Wait();

        Assert.Multiple(() =>
        {
            Assert.That(_fixture.Shell.CheckRecords.Of(Records).Read().StalledBecause,
                Does.Contain(_fixture.Shell.Board.Card(key)!.Run.StartFailure).And.Contain("Access is denied")
                    .And.Not.Contain("works in a copy").And.Not.Contain("it could not be started"));
        });
    }

    [Test]
    public void AStartHeldBackByItsProject_SaysSo_NotItsLastRefusal()
    {
        MakeItsCardInAnEarlierPass();
        string key = Card(WorkstreamRole.Tester).Key;
        _fixture.Plans.Update(key, plan => plan with { Cwd = _scratch.FolderOf("step") });
        _fixture.Shell.Refresh();
        _fixture.Shell.CheckCards.Start(key, "Test it.");
        _fixture.Settings.Settings = _fixture.Settings.Settings with { ClosedProjects = new Dictionary<string, ProjectClosure> { [Project] = new ProjectClosure(ProjectClosureKind.Closed, Nine) } };

        Assert.That(_fixture.Shell.CheckCards.Start(key, "Test it."), Does.Contain("Its project is closed").And.Not.Contain("works in a copy"));
    }

    [Test]
    public void AStartItsOwnPauseHoldsBack_SaysSo_NotItsLastRefusal()
    {
        MakeItsCardInAnEarlierPass();
        string key = Card(WorkstreamRole.Tester).Key;
        _fixture.Plans.Update(key, plan => plan with { Cwd = _scratch.FolderOf("step") });
        _fixture.Shell.Refresh();
        _fixture.Shell.CheckCards.Start(key, "Test it.");
        WorkstreamCardViewModel card = _fixture.Shell.Board.Card(key)!;
        card.Workstream = card.Workstream.Pause();

        Assert.That(_fixture.Shell.CheckCards.Start(key, "Test it."), Is.EqualTo($"{card.Title} is marked paused or blocked"));
    }

    [Test]
    public void AStartHeldForAnInput_SaysSo()
    {
        MakeItsCardInAnEarlierPass();
        string key = Card(WorkstreamRole.Tester).Key;
        _fixture.Card("other");
        _fixture.Shell.Refresh();
        _links.Add(LinkKind.HandsOver, "other", key, output: "HANDOFF.md");
        _fixture.Shell.Chains!.Update();

        Assert.That(_fixture.Shell.CheckCards.Start(key, "Test it."), Is.EqualTo("it waits for what a link is to hand it"));
    }

    [Test]
    public void AStartRefusedWhileItsWorktreesWereMade_GivesThatReason_OnItsBoxAndItsCard_NeverAnEarlierOne()
    {
        CheckStepFacts step = _fixture.Shell.CheckStepOf(_fixture.Shell.Board.Card("step")!.Workstream)!;
        string key = _fixture.Shell.CheckCards.CardFor(step with { Worktree = _worktree }, WorkstreamRole.Reviewer, [], "Review it.");
        _fixture.Shell.Refresh();
        _fixture.Processes.Takes = () => throw new InvalidOperationException("Access is denied");
        Assert.That(_fixture.Shell.CheckCards.Start(key, "Review it."), Does.Contain("Access is denied"));

        TaskCompletionSource git = new TaskCompletionSource();
        StartRecheck recheck = new StartRecheck(() => _fixture.Settings.Settings);
        _fixture.Shell.WorktreeStarts.WhyNotNow = asked => recheck.WhyNotNow(_fixture.Shell.Board.Card(asked.Key)!.Workstream, live: false);
        _fixture.Shell.WorktreeStarts.OffThread = async (_, prepare) =>
        {
            await git.Task;

            return prepare();
        };

        Assert.That(_fixture.Shell.CheckCards.Start(key, "Review it."), Is.Null, "it is starting");
        WorkstreamCardViewModel card = _fixture.Shell.Board.Card(key)!;
        Assert.That(card.Run.StartFailure, Is.Null, "the earlier refusal is over");
        card.Workstream = card.Workstream.Pause();
        _fixture.Shell.Board.Persist(card);
        git.SetResult();

        Assert.That(() => _fixture.Shell.PieceCardOf(card).StartFailure, Is.EqualTo("it was paused or blocked meanwhile").After(5000, 20));
        Assert.That(card.Run.Line, Is.EqualTo("Failed to start: it was paused or blocked meanwhile"));
        Assert.That(_fixture.Shell.Chains!.WaitingForYou.StartRefusals, Is.Empty, "his own pause waits for nothing from him");

        _fixture.Shell.Refresh();
        Assert.That(card.Run.StartFailure, Is.Not.Null, "it is still paused");
        card.Workstream = FlaggedStart.Cleared(card.Workstream);
        _fixture.Shell.Board.Persist(card);
        _fixture.Shell.Refresh();
        Assert.That(card.Run.StartFailure, Is.Null, "nothing holds it now");
    }

    [Test]
    public void ATabRefusedAfterThePassWentOn_IsTheReasonItsBoxGives_ThoughItsCardRanInAnEarlierPass()
    {
        MakeItsCardInAnEarlierPass();
        string key = Card(WorkstreamRole.Tester).Key;
        _fixture.Shell.RunInTabCommand.Execute(_fixture.Shell.Board.Card(key));
        _fixture.Processes.Takes = () => throw new InvalidOperationException("Access is denied");
        TaskCompletionSource opening = new TaskCompletionSource();
        _fixture.Shell.CardStarts.OffThread = async (_, open) =>
        {
            await opening.Task;

            return open();
        };

        Assert.That(_fixture.Shell.CheckCards.Start(key, "Test it."), Is.Null, "it is starting");
        opening.SetResult();
        Assert.That(() => _fixture.Shell.CardStarts.IsStarting(key), Is.False.After(5000, 20));
        _fixture.Shell.Board.Card(key)!.Lifecycle = SessionLifecycle.Ended;

        Assert.That(() => _fixture.Shell.PieceCardOf(_fixture.Shell.Board.Card(key)!).StartFailure, Does.Contain("Access is denied").After(5000, 20));
    }

    private StepChecks Checks() => new(
        key => _fixture.Shell.Board.Card(key)?.Workstream is { } builder ? _fixture.Shell.CheckStepOf(builder) : null,
        _ => null, _ => string.Empty, _fixture.Shell.CheckRecords, _fixture.Shell.CheckCards,
        key => _fixture.Shell.Board.Card(key)?.Workstream is { } builder ? _scratch.SourceOf(builder) : null,
        _scratch, _log, new OneAtATime(), _fixture.Shell.Refreshes, () => "The coding rules.");

    // Only a card already placed in the project has its row's worktree added to it as it starts.
    private void MakeItsCardInAnEarlierPass()
    {
        CheckStepFacts step = _fixture.Shell.CheckStepOf(_fixture.Shell.Board.Card("step")!.Workstream)!;
        _fixture.Shell.CheckCards.CardFor(step with { Worktree = _worktree }, WorkstreamRole.Tester, [], "Test it.");
        _fixture.Shell.Refresh();

        Assert.That(Card(WorkstreamRole.Tester).Project, Is.EqualTo(Project));
    }

    private Workstream Card(WorkstreamRole role) => _fixture.Shell.Board.Cards.Select(card => card.Workstream)
        .Single(card => card.Role == role && card.ChecksFor == "step");

    private string Head(string folder) => _repos.Must(folder, "rev-parse", "HEAD").Output.Trim();

    // Stands for the session's build: a process working in the folder, with the file it builds open.
    private static Process BuildIn(string folder)
    {
        string built = Path.Combine(folder, "app.dll");
        Process build = Process.Start(new ProcessStartInfo("cmd.exe", "/d /c ping -n 60 127.0.0.1 > app.dll")
        {
            WorkingDirectory = folder, UseShellExecute = false, CreateNoWindow = true,
        })!;

        Assert.That(() => File.Exists(built), Is.True.After(10000, 20), "the build never started");
        Assert.That(() => File.Delete(built), Throws.InstanceOf<IOException>(), "the build holds its file open");

        return build;
    }

    private sealed class OneAtATime : IWindowThread
    {
        public Task<T> Run<T>(Func<T> work) => Task.FromResult(work());
    }

    private sealed class Log : ICheckLog
    {
        public List<Exception> Failures { get; } = [];

        public void Did(string builder, string what)
        {
        }

        public void Failed(string builder, Exception exception) => Failures.Add(exception);
    }
}
