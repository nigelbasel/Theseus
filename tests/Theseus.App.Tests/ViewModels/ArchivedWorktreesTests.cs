using Theseus.App.ViewModels;
using Theseus.Model.Domain;
using Theseus.Model.Projects;
using Theseus.Model.Worktrees;
using Theseus.Tests.Projects;
using Theseus.Tests.Worktrees;

namespace Theseus.Tests.ViewModels;

/// <summary>
/// Archiving a card with worktrees, with real git: it is archived at once, its worktrees are looked at in the background, and
/// only then is the user asked which to remove.
/// </summary>
[TestFixture]
public class ArchivedWorktreesTests
{
    private const string Project = "a-project";

    private const string Objective =
        "## Phase 0: Start\n\n### Objective 0.1: Something\n- [ ] A criterion.\n\n**Pipeline:** feature\n"
        + "| Workstream | Slug | Branch | Repos |\n|---|---|---|---|\n| one | one | owner/one | a-repo |\n| two | two | owner/two | a-repo |\n";

    private readonly List<IReadOnlyList<string>> _asked = [];
    private HeldReads _held = null!;
    private ScratchRepos _repos = null!;
    private TestProjectsFolder _projects = null!;
    private ShellFixture _fixture = null!;

    private ShellViewModel Shell => _fixture.Shell;

    [SetUp]
    public void SetUp()
    {
        _asked.Clear();
        _held = new HeldReads();
        _repos = new ScratchRepos();
        _repos.Repo("a-repo");
        _projects = TestProjectsFolder.Create();
        _projects.Write($"{Project}/{ProjectFile.FileName}", TestProjectsFolder.ProjectText("A project", body: Objective));
        _fixture = new ShellFixture(new DateTimeOffset(2026, 12, 31, 9, 0, 0, TimeSpan.Zero));
        _fixture.Settings.Settings = _fixture.Settings.Settings with
        {
            ProjectsFolder = _projects.Folder, ClonesFolder = _repos.Clones, WorktreesFolder = _repos.Worktrees,
        };
        _fixture.Card("one");
        _fixture.Card("two");
        _fixture.Card("aside");
        Shell.Git = _repos.Git;
        Shell.Reconcile.Run();
        Assert.That(SpinWait.SpinUntil(() =>
        {
            _fixture.Dispatcher.RunAll();

            return new[] { "one", "two" }.All(key => Shell.Board.Card(key)?.Workstream.Project == Project);
        }, TimeSpan.FromSeconds(10)), Is.True, "the cards were never placed in the project");
        MakeWorktree("one");
        MakeWorktree("two");
        TickEverythingAfter(() => { });
        Shell.ReadOffThread = _held.Run;
    }

    [TearDown]
    public void TearDown()
    {
        _fixture.Dispose();
        _projects.Dispose();
        _repos.Dispose();
    }

    [Test]
    public void TheCardIsArchivedAtOnce_AndItsWorktreesAreLookedAtAndRemovedInTheBackground()
    {
        Shell.ArchiveCardCommand.Execute(Shell.Board.Card("one"));
        (object? Card, string Notice, string Shown, int Asked) atThePress = (Shell.Board.Card("one"), Shell.Notice, Shell.BusyLine.Text, _asked.Count);
        LandUntil(() => _asked.Count > 0);
        (string Shown, bool IsThere) whileRemoving = (Shell.BusyLine.Text, Directory.Exists(Folder("one")));
        _held.LandAll();

        Assert.Multiple(() =>
        {
            Assert.That(atThePress, Is.EqualTo(((object?)null, "Archived Card one. It is under Archived until you restore it.", "Looking for worktrees to remove…", 0)));
            Assert.That(whileRemoving, Is.EqualTo(("Removing 1 worktree…", true)));
            Assert.That(Directory.Exists(Folder("one")), Is.False);
            Assert.That(Shell.Notice, Does.EndWith("until you restore it. Removed 1 worktree; every branch is kept."));
        });
    }

    [Test]
    public void ACardRestoredWhileGitLooks_KeepsItsWorktrees_AndNothingIsAsked()
    {
        Shell.ArchiveCardCommand.Execute(Shell.Board.Card("one"));
        Shell.Board.Restore(["one"]);
        _held.LandAll();

        Assert.That((_asked.Count, Directory.Exists(Folder("one"))), Is.EqualTo((0, true)));
    }

    [Test]
    public void AWorktreeAnotherCardHasTakenUpWhileGitLooks_IsNotOffered()
    {
        Shell.ArchiveCardCommand.Execute(Shell.Board.Card("one"));
        Shell.SelectCardCommand.Execute(Shell.Board.Card("aside"));
        Shell.Drawer.EditSetupCommand.Execute(null);
        Shell.Drawer.NewDirectory = Folder("one");
        Shell.Drawer.AddDirectoryCommand.Execute(null);
        Shell.Drawer.SaveCommand.Execute(null);
        _held.LandAll();

        Assert.That((_asked.Count, Directory.Exists(Folder("one"))), Is.EqualTo((0, true)));
    }

    [Test]
    public void ACardRestoredWhileTheUserAnswers_KeepsItsWorktrees_AndThatIsSaid()
    {
        TickEverythingAfter(() => Shell.Board.Restore(["one"]));

        Shell.ArchiveCardCommand.Execute(Shell.Board.Card("one"));
        _held.LandAll();

        Assert.That((_asked.Count, Directory.Exists(Folder("one"))), Is.EqualTo((1, true)));
        Assert.That(Shell.Notice, Does.Contain("Removed 0 worktrees").And.Contain("was kept: a card works in it again"));
    }

    [Test]
    public void ACardRestoredWhileAnothersWorktreeIsRemoved_KeepsItsOwn()
    {
        HashSet<string> archived = ["one", "two"];
        ArchivedWorktrees[] cards = [.. archived.Select(key => new ArchivedWorktrees(key, Shell.WorktreeRequestFor(Shell.Board.Card(key)!.Workstream)!))];
        PressesOnce presses = new((_, work) => _held.Run(null!, work).ContinueWith(landed => landed.Result(), TaskContinuationOptions.ExecuteSynchronously), new BackgroundLog());
        WorktreeRemovalOffers offers = new(() => _repos.Git, presses, () => [], archived.Contains, list => [.. list.Rows.Select(row => row.Key)], _ => { });

        Task offered = offers.Offer(_repos.Worktrees, cards);
        _held.LandOne();
        archived.Remove("two");
        _held.LandAll();

        Assert.That(offered.IsCompletedSuccessfully, Is.True);
        Assert.That((Directory.Exists(Folder("one")), Directory.Exists(Folder("two"))), Is.EqualTo((false, true)));
    }

    [Test]
    public void TheArchiveShownWhileGitLooks_ChangesNothingOfWhatIsOffered()
    {
        Shell.ArchiveCardCommand.Execute(Shell.Board.Card("one"));
        Shell.Board.ShowArchived = true;
        _held.LandAll();

        Assert.That((_asked.Count, Directory.Exists(Folder("one")), Directory.Exists(Folder("two"))), Is.EqualTo((1, false, true)));
    }

    [Test]
    public void ASecondArchive_IsAskedAbout_OnlyOnceTheFirstIsDone()
    {
        Shell.ArchiveCardCommand.Execute(Shell.Board.Card("one"));
        Shell.ArchiveCardCommand.Execute(Shell.Board.Card("two"));
        LandUntil(() => _asked.Count > 0);
        bool firstIsThere = Directory.Exists(Folder("one"));
        int askedMeanwhile = _asked.Count;
        LandUntil(() => _asked.Count > 1);
        bool firstIsStillThere = Directory.Exists(Folder("one"));
        _held.LandAll();

        Assert.That((firstIsThere, askedMeanwhile, firstIsStillThere, _asked.Count), Is.EqualTo((true, 1, false, 2)));
        Assert.That(Directory.Exists(Folder("two")), Is.False);
    }

    [Test]
    public void AWorktreeWithChanges_IsKept_AndNamed()
    {
        File.WriteAllText(Path.Combine(Folder("one"), "draft.txt"), "not committed");

        Shell.ArchiveCardCommand.Execute(Shell.Board.Card("one"));
        _held.LandAll();

        Assert.That((_asked.Count, Directory.Exists(Folder("one"))), Is.EqualTo((0, true)));
        Assert.That(Shell.Notice, Does.Contain("Kept ").And.EndWith("uncommitted changes or ignored files."));
    }

    [Test]
    public void GitThatCannotRun_IsSaid_AndHoldsUpNoLaterArchive()
    {
        Shell.Git = new NoGit();
        Shell.ArchiveCardCommand.Execute(Shell.Board.Card("one"));
        _held.LandAll();
        string said = Shell.Notice;
        Shell.Git = _repos.Git;
        Shell.ArchiveCardCommand.Execute(Shell.Board.Card("two"));
        _held.LandAll();

        Assert.That(said, Does.EndWith("The worktrees could not be looked at, so they are kept: git is not installed"));
        Assert.That((Directory.Exists(Folder("one")), Directory.Exists(Folder("two"))), Is.EqualTo((true, false)));
    }

    private void TickEverythingAfter(Action meanwhile) => Shell.AskChecklist = list =>
    {
        meanwhile();
        _asked.Add([.. list.Rows.Select(row => row.Label)]);

        foreach (ChecklistRowViewModel row in list.Rows)
        {
            row.IsTicked = true;
        }

        return list.Ticked;
    };

    private string Folder(string card) => Path.Combine(_repos.Worktrees, card, "a-repo");

    private void MakeWorktree(string key)
    {
        WorktreePreparation made = new WorktreePreparer(_repos.Git).Prepare(Shell.WorktreeRequestFor(Shell.Board.Card(key)!.Workstream)!);

        Assert.That((made.Refusal, Directory.Exists(Folder(key))), Is.EqualTo(((string?)null, true)));
    }

    private void LandUntil(Func<bool> isReached)
    {
        while (!isReached())
        {
            Assert.That(_held.Waiting, Is.Positive, "nothing is left to wait for");
            _held.LandOne();
        }
    }

    private sealed class NoGit : IGit
    {
        public GitResult Run(string workingDirectory, params string[] arguments) => throw new IOException("git is not installed");
    }
}
