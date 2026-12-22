using Theseus.Model.Projects;
using Theseus.Model.Worktrees;

namespace Theseus.App.Services;

/// <summary>What a step's commits did to the tests that were there when its branch was made. Runs git, so it is used off the window's thread.</summary>
public sealed class StepTestChanges(IGit git)
{
    /// <summary>The comparison, or why it could not be made.</summary>
    public TestComparison Of(CheckStepFacts step)
    {
        ArgumentNullException.ThrowIfNull(step);

        if (step.Worktree.Length == 0)
        {
            return new TestComparison("it has no worktree of its own");
        }

        if (step.BaseBranch.Length == 0)
        {
            return new TestComparison("the project names no primary branch to compare with");
        }

        GitResult made = git.Run(step.Worktree, "merge-base", "HEAD", $"refs/remotes/origin/{step.BaseBranch}");

        if (!made.Succeeded)
        {
            made = git.Run(step.Worktree, "merge-base", "HEAD", $"refs/heads/{step.BaseBranch}");
        }

        if (!made.Succeeded)
        {
            return new TestComparison($"the commit its branch was made from was not found: {made.FirstErrorLine}");
        }

        GitResult head = git.Run(step.Worktree, "rev-parse", "HEAD");
        string from = made.Output.Trim();

        if (head.Succeeded && head.Output.Trim() == from)
        {
            return new TestComparison($"its work is in {step.BaseBranch} already, or it has no commit of its own");
        }

        TestComparison compared = Between(step, from);

        // The base moves on when the branch lands or takes the primary in, and an earlier weakening then lies before it.
        List<TestComparison> earlier = [.. step.ComparedFrom.Where(commit => commit != from).Select(commit => Between(step, commit))];

        return earlier.Append(compared).FirstOrDefault(each => each.NotMadeBecause is not null) ?? compared with
        {
            From = [from, .. step.ComparedFrom.Where(commit => commit != from)],
            StillWeakened = [.. earlier.SelectMany(each => each.Weakenings).Select(weakening => weakening.Text)],
        };
    }

    private TestComparison Between(CheckStepFacts step, string from)
    {
        GitResult diff = git.Run(step.Worktree, "-c", "core.quotePath=false", "diff", "--no-color", "--no-ext-diff", "--no-textconv", "--no-renames",
            "--src-prefix=a/", "--dst-prefix=b/", "--unified=1000000", from, "HEAD");

        return diff.Succeeded
            ? new TestChanges(new WholeFileDiff(diff.Output).Files).Compare()
            : new TestComparison($"git could not compare it: {diff.FirstErrorLine}");
    }
}
