using Theseus.App.Services;
using Theseus.Model.Worktrees;

namespace Theseus.Tests.Checks;

/// <summary>Whether a step has been worked on since it was last checked, as git counts it.</summary>
[TestFixture]
public class CommitsSinceCheckTests
{
    [Test]
    public void TheCommitsAfterTheOneChecked_AreCounted_InTheStepsWorktree()
    {
        CountingGit git = new CountingGit(new GitResult(0, "3\n", string.Empty));

        Assert.That(new CommitsSinceCheck(git, _ => @"C:\work\step").Of("step", "abc1234"), Is.EqualTo(3));
        Assert.That(git.Ran.Single(), Is.EqualTo(@"C:\work\step: rev-list --count --first-parent --no-merges abc1234..HEAD"));
    }

    [Test]
    public void ACommitGitDoesNotKnow_IsNotCounted() =>
        Assert.That(new CommitsSinceCheck(new CountingGit(new GitResult(128, string.Empty, "fatal: bad revision")), _ => @"C:\work\step").Of("step", "abc1234"), Is.Null);

    [TestCase("--output=x")]
    [TestCase("")]
    [TestCase("main")]
    public void WhatIsNotACommit_NeverReachesGit(string commit)
    {
        CountingGit git = new CountingGit(new GitResult(0, "3", string.Empty));

        Assert.That(new CommitsSinceCheck(git, _ => @"C:\work\step").Of("step", commit), Is.Null);
        Assert.That(git.Ran, Is.Empty);
    }

    [Test]
    public void AStepWithNoWorktree_IsNotCounted() =>
        Assert.That(new CommitsSinceCheck(new CountingGit(new GitResult(0, "3", string.Empty)), _ => null).Of("step", "abc1234"), Is.Null);

    private sealed class CountingGit(GitResult answer) : IGit
    {
        public List<string> Ran { get; } = [];

        public GitResult Run(string workingDirectory, params string[] arguments)
        {
            Ran.Add($"{workingDirectory}: {string.Join(' ', arguments)}");

            return answer;
        }
    }
}
