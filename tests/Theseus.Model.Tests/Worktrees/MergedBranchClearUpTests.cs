using Theseus.Model.Worktrees;

namespace Theseus.Tests.Worktrees;

/// <summary>Clearing up after merged work, with real git: what goes, and each thing that must never go.</summary>
[TestFixture]
public class MergedBranchClearUpTests
{
    private const string Primary = "owner/project";
    private const string Branch = "owner/piece";

    private ScratchRepos _scratch = null!;
    private string _clone = null!;
    private string _worktree = null!;

    [SetUp]
    public void SetUp()
    {
        _scratch = new ScratchRepos();
        _clone = _scratch.Repo("alpha");
        _scratch.RemoteBranch(_clone, Primary);
        _worktree = Path.GetFullPath(Path.Combine(_scratch.Worktrees, "piece", "alpha"));
        _scratch.Must(_clone, "worktree", "add", "-b", Branch, _worktree, $"origin/{Primary}");
        Change("one");
        _scratch.Must(_worktree, "push", "origin", Branch);
    }

    [TearDown]
    public void TearDown() => _scratch.Dispose();

    [Test]
    public void MergedWork_LeavesNoWorktree_NoLocalBranch_AndNoBranchOnTheServer()
    {
        Merge();

        Assert.That(Remove(Find()), Is.Null);

        Assert.That(Directory.Exists(_worktree), Is.False, "the worktree");
        Assert.That(_scratch.BranchExists(_clone, Branch), Is.False, "the local branch");
        Assert.That(OnTheServer(Branch), Is.Null, "the server's branch");
        Assert.That(OnTheServer(Primary), Is.Not.Null);
        Assert.That(Find().IsEmpty, Is.True, "nothing is left to find");
    }

    [Test]
    public void MergedWork_WhoseWorktreeHasGone_IsFoundThroughTheRowsRepos()
    {
        Merge();
        _scratch.Must(_clone, "worktree", "remove", _worktree);

        MergedBranchList found = Find(cardFolders: []);

        Assert.That(found.Merged.Single().Worktrees, Is.Empty);
        Assert.That(Remove(found), Is.Null);
        Assert.That(_scratch.BranchExists(_clone, Branch), Is.False);
        Assert.That(OnTheServer(Branch), Is.Null);
    }

    [Test]
    public void MergedWork_WithNoClonesFolder_IsFoundThroughTheCardsFolders()
    {
        Merge();

        Assert.That(Find(clones: null).Merged.Single().ClonePath, Is.EqualTo(_clone));
    }

    [Test]
    public void AnUnmergedCommit_KeepsEverything()
    {
        Merge();
        Change("two");

        AssertKept(Find(), "does not hold every commit");
    }

    [Test]
    public void ACommitOnlyTheServersBranchHas_KeepsEverything()
    {
        Merge();
        Change("two");
        _scratch.Must(_worktree, "push", "origin", Branch);
        _scratch.Must(_worktree, "reset", "--hard", "HEAD~1");

        AssertKept(Find(), "does not hold every commit");
    }

    [Test]
    public void WorkMergedOnlyIntoTheLocalPrimary_KeepsEverything()
    {
        _scratch.Must(_clone, "branch", Primary, Branch);

        AssertKept(Find(), "does not hold every commit");
    }

    [Test]
    public void ASquashMergedBranch_IsLeft_AndSaidToNeedDeletingByHand()
    {
        string other = Path.Combine(_scratch.Root, "other");
        _scratch.Must(_clone, "worktree", "add", "--detach", other, $"origin/{Primary}");
        File.WriteAllText(Path.Combine(other, "one.txt"), "one");
        _scratch.Commit(other, "squashed");
        _scratch.Must(other, "push", "origin", $"HEAD:refs/heads/{Primary}");

        AssertKept(Find(), "squash-merged");
    }

    [Test]
    public void AWorktreeWithChanges_IsKept_WithItsBranches()
    {
        Merge();
        File.WriteAllText(Path.Combine(_worktree, "draft.txt"), "not committed");

        Assert.That(Remove(Find()), Does.Contain("uncommitted changes"));
        AssertNothingWent();
    }

    [Test]
    public void AWorktreeWithAnIgnoredFileThatIsNotBuildOutput_IsKept_WithItsBranches()
    {
        Merge();
        File.WriteAllText(Path.Combine(_worktree, "settings.local.json"), "{}");

        Assert.That(Remove(Find()), Does.Contain("ignored files"));
        AssertNothingWent();
    }

    [Test]
    public void AWorktreeAnotherCardWorksIn_KeepsEverything()
    {
        Merge();

        AssertKept(Find(isUsedElsewhere: folder => folder == _worktree), "another card works in");
    }

    [Test]
    public void ABranchCheckedOutInTheCloneItself_IsKept()
    {
        Merge();
        _scratch.Must(_clone, "worktree", "remove", _worktree);
        _scratch.Must(_clone, "checkout", Branch);

        MergedBranchList found = Find();

        Assert.That(found.Merged, Is.Empty);
        Assert.That(found.Kept.Single(), Does.Contain("checked out in the clone itself"));
    }

    [Test]
    public void AServerBranchThatMovedSinceTheCheck_IsKept()
    {
        Merge();
        MergedBranchList found = Find();
        string other = Path.Combine(_scratch.Root, "other");
        _scratch.Must(_clone, "worktree", "add", "--detach", other, Branch);
        File.WriteAllText(Path.Combine(other, "late.txt"), "late");
        _scratch.Commit(other, "late");
        _scratch.Must(other, "push", "origin", $"HEAD:refs/heads/{Branch}");

        Assert.That(Remove(found), Does.Contain("on the server"));
        Assert.That(OnTheServer(Branch), Is.EqualTo(_scratch.Must(other, "rev-parse", "HEAD").Output.Trim()));
    }

    [Test]
    public void AServerThatRefusesTheDeletion_LeavesTheWorktree_SoItIsFoundAgainWithNoClonesFolder()
    {
        Merge();
        _scratch.Must(Path.Combine(_scratch.Root, "origins", "alpha.git"), "config", "receive.denyDeletes", "true");

        Assert.That(Remove(Find(clones: null)), Does.Contain("the server refused to delete it"));
        AssertNothingWent();
        Assert.That(Find(clones: null).Merged.Single().Branch, Is.EqualTo(Branch));
    }

    [Test]
    public void ALocalBranchThatMovedSinceTheCheck_IsKept_WithItsWorktree()
    {
        Merge();
        MergedBranchList found = Find();
        Change("late");

        Assert.That(Remove(found), Does.Contain("has moved"));
        AssertNothingWent();
    }

    [TestCase(Primary)]
    [TestCase("main")]
    [TestCase("none")]
    [TestCase(null)]
    public void APrimaryATrunkOrNoBranch_IsNeverLookedAt(string? branch)
    {
        Merge();

        Assert.That(Find(branch: branch).IsEmpty, Is.True);
    }

    [Test]
    public void AnotherProjectsPrimary_IsNeverLookedAt()
    {
        Merge();

        Assert.That(Find(isPrimary: branch => branch == Branch).IsEmpty, Is.True);
    }

    [Test]
    public void TheServersDefaultBranch_IsKept_WhateverItIsCalled()
    {
        Merge();
        _scratch.Must(Path.Combine(_scratch.Root, "origins", "alpha.git"), "symbolic-ref", "HEAD", $"refs/heads/{Branch}");

        AssertKept(Find(), "default branch");
    }

    [TestCase("worktree list", "could not be listed")]
    [TestCase("rev-parse --verify", "could not be read")]
    [TestCase("fetch", "could not be fetched")]
    [TestCase("merge-base", "does not hold every commit")]
    [TestCase("status", "uncommitted changes")]
    public void AGitThatFailsOnOneQuestion_KeepsEverything(string question, string because)
    {
        Merge();
        File.WriteAllText(Path.Combine(_worktree, "draft.txt"), "not committed");
        FailingGit git = new(_scratch.Git, question);

        MergedBranchList found = Find(cardFolders: [], git: git);
        List<string> left = [.. found.Kept, .. found.Merged.Select(new MergedBranchClearUp(git).Remove).OfType<string>()];

        Assert.That(left.Single(), Does.Contain(because));
        AssertNothingWent();
    }

    [Test]
    public void ACardsFolderWhoseCloneCannotBeFound_IsSaid()
    {
        Merge();

        MergedBranchList found = Find(clones: null, git: new FailingGit(_scratch.Git, "worktree list"));

        Assert.That(found.Merged, Is.Empty);
        Assert.That(found.Kept.Single(), Does.Contain(_worktree).And.Contain("could not be listed"));
    }

    [Test]
    public void AServerThatCannotBeRead_KeepsEverything()
    {
        Merge();
        _scratch.Must(_clone, "remote", "set-url", "origin", Path.Combine(_scratch.Root, "gone.git"));

        MergedBranchList found = Find();

        Assert.That(found.Merged, Is.Empty);
        Assert.That(found.Kept.Single(), Does.Contain("could not be read"));
        Assert.That(Directory.Exists(_worktree), Is.True);
    }

    [Test]
    public void AServerThatCannotBeRead_IsSaid_EvenWithNoLocalBranch_AndItsBranchIsFoundOnceItCan()
    {
        Merge();
        _scratch.Must(_clone, "worktree", "remove", _worktree);
        _scratch.Must(_clone, "branch", "-D", Branch);
        string origin = _scratch.Must(_clone, "remote", "get-url", "origin").Output.Trim();
        _scratch.Must(_clone, "remote", "set-url", "origin", Path.Combine(_scratch.Root, "gone.git"));

        Assert.That(Find().IsServerUnread, Is.True);

        _scratch.Must(_clone, "remote", "set-url", "origin", origin);
        MergedBranchList found = Find();

        Assert.That(found.IsServerUnread, Is.False);
        Assert.That(Remove(found), Is.Null);
        Assert.That(OnTheServer(Branch), Is.Null);
    }

    private MergedBranchList Find(string? branch = Branch, IReadOnlyList<string>? cardFolders = null, string? clones = "",
        Func<string, bool>? isPrimary = null, Func<string, bool>? isUsedElsewhere = null, IGit? git = null) =>
        new MergedBranchClearUp(git ?? _scratch.Git).Find(
            new WorktreeRequest("piece", branch, "alpha", null, null, Primary, clones is null ? null : _scratch.Clones, _scratch.Worktrees),
            cardFolders ?? [_worktree], isPrimary ?? (_ => false), isUsedElsewhere ?? (_ => false));

    private string? Remove(MergedBranchList found) => new MergedBranchClearUp(_scratch.Git).Remove(found.Merged.Single());

    private void Change(string name)
    {
        File.WriteAllText(Path.Combine(_worktree, $"{name}.txt"), name);
        _scratch.Commit(_worktree, name);
    }

    private void Merge() => _scratch.Must(_worktree, "push", "origin", $"HEAD:refs/heads/{Primary}");

    private string? OnTheServer(string branch) =>
        _scratch.Must(_clone, "ls-remote", "origin", $"refs/heads/{branch}").Output.Split('\t')[0] is { Length: > 0 } tip ? tip : null;

    private void AssertKept(MergedBranchList found, string because)
    {
        Assert.That(found.Merged, Is.Empty);
        Assert.That(found.Kept.Single(), Does.Contain(because));
        AssertNothingWent();
    }

    private void AssertNothingWent()
    {
        Assert.That(Directory.Exists(_worktree), Is.True, "the worktree");
        Assert.That(_scratch.BranchExists(_clone, Branch), Is.True, "the local branch");
        Assert.That(OnTheServer(Branch), Is.Not.Null, "the server's branch");
    }
}
