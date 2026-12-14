using Theseus.Model.Reporting;
using Theseus.Model.Worktrees;

namespace Theseus.Tests.Reporting;

[TestFixture]
public class MergedWorkTests
{
    private const string Branch = "owner/piece";
    private const string Commit = "abc\trefs/heads/owner/piece@{2026-12-10T09:00:00+00:00}\tcommit: The fix\n";
    private const string Cut = "abc\trefs/heads/owner/piece@{2026-12-09T09:00:00+00:00}\tbranch: Created from owner/project\n";
    private static readonly DateTimeOffset Nine = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    private string _folder = string.Empty;

    [SetUp]
    public void SetUp()
    {
        _folder = Directory.CreateTempSubdirectory("merged-work").FullName;
        CheckOut(Branch);
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    [Test]
    public void ABranchWhoseCommitsAreAllInThePrimary_IsMerged_AsOfItsLastCommit()
    {
        Assert.That(Last(new FakeGit(Commit + Cut, isMerged: true)), Is.EqualTo(Nine));
    }

    [Test]
    public void ABranchWithCommitsNotInThePrimary_IsNotMerged()
    {
        Assert.That(Last(new FakeGit(Commit + Cut, isMerged: false)), Is.Null);
    }

    [Test]
    public void ABranchWithNoCommitsOfItsOwn_HasNothingMerged_ThoughThePrimaryHoldsIt()
    {
        Assert.That(Last(new FakeGit(Cut, isMerged: true)), Is.Null);
    }

    [Test]
    public void AFolderOnAnotherBranch_IsNotTheCardsWork()
    {
        CheckOut("owner/another");

        Assert.That(Last(new FakeGit(Commit, isMerged: true)), Is.Null);
    }

    private DateTimeOffset? Last(IGit git) => new MergedWork([_folder], Branch, "owner/project").LastCommitUtc(git);

    private void CheckOut(string branch)
    {
        Directory.CreateDirectory(Path.Combine(_folder, ".git"));
        File.WriteAllText(Path.Combine(_folder, ".git", "HEAD"), $"ref: refs/heads/{branch}\n");
    }

    private sealed class FakeGit(string reflog, bool isMerged) : IGit
    {
        public GitResult Run(string workingDirectory, params string[] arguments) =>
            arguments[0] == "reflog" ? new GitResult(0, reflog, string.Empty) : new GitResult(isMerged ? 0 : 1, string.Empty, string.Empty);
    }
}
