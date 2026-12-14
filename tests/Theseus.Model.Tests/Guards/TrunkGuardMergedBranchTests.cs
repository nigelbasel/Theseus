namespace Theseus.Tests.Guards;

/// <summary>
/// The trunk guard on deleting a branch: a branch whose work a trunk already holds is deleted without asking, local
/// or remote; any other asks the owner, however many other branches hold its work; the trunk is never deleted.
/// </summary>
[TestFixture]
public class TrunkGuardMergedBranchTests
{
    private readonly GuardRun _guard = new("tools/guards/trunk-guard.js");
    private string _root = string.Empty;
    private string _remote = string.Empty;
    private string _repo = string.Empty;

    [SetUp]
    public void ARepoWithMergedAndUnmergedBranches_PushedToARemote()
    {
        _root = Path.Combine(Path.GetTempPath(), "theseus-trunk-guard-merged", Guid.NewGuid().ToString("N"));
        _remote = Path.Combine(_root, "remote.git");
        _repo = Path.Combine(_root, "repo");
        Directory.CreateDirectory(_remote);
        Directory.CreateDirectory(_repo);

        GuardRun.Git(_remote, "init", "-q", "--bare", "-b", "main");
        GuardRun.Git(_repo, "init", "-q", "-b", "main");
        Commit("first");
        GuardRun.Git(_repo, "checkout", "-q", "-b", "team/merged");
        Commit("merged work");
        GuardRun.Git(_repo, "checkout", "-q", "main");
        GuardRun.Git(_repo, "merge", "-q", "--ff-only", "team/merged");
        GuardRun.Git(_repo, "checkout", "-q", "-b", "team/open");
        Commit("open work");
        GuardRun.Git(_repo, "branch", "team/open-copy");
        GuardRun.Git(_repo, "checkout", "-q", "-b", "team/primary", "main");
        Commit("primary work");
        GuardRun.Git(_repo, "branch", "team/workstream");
        GuardRun.Git(_repo, "checkout", "-q", "main");
        GuardRun.Git(_repo, "remote", "add", "origin", _remote);
        GuardRun.Git(_repo, "push", "-q", "origin", "main", "team/merged", "team/open", "team/primary");
    }

    [TearDown]
    public void RemoveTheRepos()
    {
        if (!Directory.Exists(_root))
        {
            return;
        }

        foreach (string file in Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(_root, recursive: true);
    }

    [TestCase("git branch -D team/merged")]
    [TestCase("git branch -d team/merged")]
    [TestCase("git push origin --delete team/merged")]
    [TestCase("git push origin :team/merged")]
    public void DeletingABranchTheTrunkAlreadyHolds_Passes(string command)
    {
        Assert.That(_guard.Decision("Bash", command, cwd: _repo), Is.Null);
    }

    [TestCase("git branch -D team/open")]
    [TestCase("git branch -D team/merged team/open")]
    [TestCase("git push origin --delete team/open")]
    [TestCase("git push origin :team/open")]
    public void DeletingABranchWithWorkOfItsOwn_AsksTheOwner(string command)
    {
        Assert.That(_guard.Decision("Bash", command, cwd: _repo), Is.EqualTo("ask"));
    }

    [TestCase("git branch -D team/primary")]
    [TestCase("git push origin --delete team/primary")]
    public void DeletingAPrimaryAWorkstreamBranchedFrom_AsksTheOwner(string command)
    {
        Assert.That(_guard.Decision("Bash", command, cwd: _repo), Is.EqualTo("ask"));
    }

    [TestCase("git branch -D team/open-copy")]
    [TestCase("git branch -D team/open team/open-copy")]
    public void TwoUnmergedBranchesAtOneCommit_DoNotVouchForEachOther(string command)
    {
        Assert.That(_guard.Decision("Bash", command, cwd: _repo), Is.EqualTo("ask"));
    }

    [TestCase("git branch -D team/primary")]
    [TestCase("git push origin --delete team/primary")]
    public void DeletingAPrimaryCheckedOutInAWorktree_AsksTheOwner_EvenOnceTheTrunkHoldsIt(string command)
    {
        GuardRun.Git(_repo, "merge", "-q", "--ff-only", "team/primary");
        GuardRun.Git(_repo, "push", "-q", "origin", "main");
        GuardRun.Git(_repo, "worktree", "add", "-q", Path.Combine(_root, "primary"), "team/primary");

        Assert.That(_guard.Decision("Bash", command, cwd: _repo), Is.EqualTo("ask"));
    }

    [Test]
    public void ABranchHeldOnlyByOneNamedLikeATrunk_AsksTheOwner()
    {
        GuardRun.Git(_repo, "branch", "team/main", "team/open");

        Assert.That(_guard.Decision("Bash", "git branch -D team/open", cwd: _repo), Is.EqualTo("ask"));
    }

    [Test]
    public void ARemoteBranchMovedOnSinceTheLastFetch_IsJudgedByItsTipOnTheRemote()
    {
        GuardRun.Git(_remote, "update-ref", "refs/heads/team/merged", "refs/heads/team/open");

        Assert.That(_guard.Decision("Bash", "git push origin --delete team/merged", cwd: _repo), Is.EqualTo("ask"));
    }

    [Test]
    public void ADeletionPushedWithTheTrunk_IsStillRefused()
    {
        Assert.That(_guard.Decision("Bash", "git push origin :team/merged main", cwd: _repo), Is.EqualTo("deny"));
    }

    [Test]
    public void ARelativeFolder_IsReadFromTheSessionsFolder()
    {
        Assert.That(_guard.Decision("Bash", "git -C repo branch -D team/merged", cwd: _root), Is.Null);
    }

    [Test]
    public void DeletingARemoteTrackingRef_AsksTheOwner()
    {
        Assert.That(_guard.Decision("Bash", "git branch -dr origin/team/open", cwd: _repo), Is.EqualTo("ask"));
    }

    [TestCase("git branch -D main")]
    [TestCase("git push origin --delete main")]
    [TestCase("git push origin :master")]
    public void DeletingTheTrunk_IsRefused(string command)
    {
        Assert.That(_guard.Decision("Bash", command, cwd: _repo), Is.EqualTo("deny"));
    }

    private void Commit(string message)
    {
        File.WriteAllText(Path.Combine(_repo, "file.txt"), message);
        GuardRun.Git(_repo, "add", "file.txt");
        GuardRun.Git(_repo, "-c", "user.name=test", "-c", "user.email=test@example.com", "commit", "-q", "-m", message);
    }
}
