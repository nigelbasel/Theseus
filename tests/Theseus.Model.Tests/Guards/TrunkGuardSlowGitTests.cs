namespace Theseus.Tests.Guards;

/// <summary>When git does not answer the trunk guard in time, deleting a branch is the owner's call, and the guard says that is why.</summary>
[TestFixture]
public class TrunkGuardSlowGitTests
{
    private string _repo = string.Empty;

    [SetUp]
    public void ARepoWithAMergedBranch()
    {
        _repo = Path.Combine(Path.GetTempPath(), "theseus-trunk-guard-slow", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_repo);
        GuardRun.Git(_repo, "init", "-q", "-b", "main");
        File.WriteAllText(Path.Combine(_repo, "file.txt"), "first");
        GuardRun.Git(_repo, "add", "file.txt");
        GuardRun.Git(_repo, "-c", "user.name=test", "-c", "user.email=test@example.com", "commit", "-q", "-m", "first");
        GuardRun.Git(_repo, "branch", "team/merged");
    }

    [TearDown]
    public void RemoveTheRepo()
    {
        foreach (string file in Directory.EnumerateFiles(_repo, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(_repo, recursive: true);
    }

    [Test]
    public void AMergedBranch_WhenGitDoesNotAnswerInTime_IsAskedAbout_SayingGitWasSlow()
    {
        GuardRun slow = new("tools/guards/trunk-guard.js", TimeSpan.FromMilliseconds(1));

        Assert.Multiple(() =>
        {
            Assert.That(slow.Decision("Bash", "git branch -d team/merged", cwd: _repo), Is.EqualTo("ask"));
            Assert.That(slow.Reason("Bash", "git branch -d team/merged", cwd: _repo), Does.StartWith("git did not answer in time"));
        });
    }

    [Test]
    public void APushNamingNoBranch_WhenGitDoesNotSayWhichBranchInTime_IsAskedAbout()
    {
        GuardRun slow = new("tools/guards/trunk-guard.js", TimeSpan.FromMilliseconds(1));

        Assert.That(slow.Reason("Bash", "git push", cwd: _repo), Does.StartWith("git did not answer in time which branch"));
    }

    [Test]
    public void APushNamingNoBranch_OnTheTrunk_IsRefusedWhenGitAnswers()
    {
        Assert.That(new GuardRun("tools/guards/trunk-guard.js").Decision("Bash", "git push", cwd: _repo), Is.EqualTo("deny"));
    }

    [Test]
    public void AMergedBranch_WhenGitAnswers_IsDeletedWithoutAsking()
    {
        Assert.That(new GuardRun("tools/guards/trunk-guard.js").Decision("Bash", "git branch -d team/merged", cwd: _repo), Is.Null);
    }
}
