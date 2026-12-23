using Theseus.Model.Projects;
using Theseus.Model.Worktrees;

namespace Theseus.App.Services;

/// <summary>What a step's commits did to the tests that were there when its branch was made. Runs git, so it is used off the window's thread.</summary>
public sealed class StepTestChanges(IGit git, IReadOnlyList<ITestLanguage> languages)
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
        string to = head.Succeeded ? head.Output.Trim() : string.Empty;

        return (to == from ? new TestComparison($"its work is in {step.BaseBranch} already, or it has no commit of its own") : Compared(step, from)) with { To = to };
    }

    private TestComparison Compared(CheckStepFacts step, string from)
    {
        TestComparison compared = Between(step, from);

        // The base moves on when the branch lands or takes the primary in, and an earlier weakening then lies before it.
        List<TestComparison> open = Since(step, step.Compared.OpenFrom, from);
        // A commit rewritten before it landed is in neither the base nor the branch, so its landing cannot be ruled out.
        bool mayHaveLanded = step.Compared.To.Any(commit => IsIn(step, commit, from) || !IsIn(step, commit, "HEAD"));
        List<TestComparison> landed = mayHaveLanded ? Since(step, step.Compared.From, from) : [];

        return open.Concat(landed).Append(compared).FirstOrDefault(each => each.NotMadeBecause is not null) ?? compared with
        {
            From = [from, .. step.Compared.OpenFrom.Where(commit => commit != from)],
            StillWeakened = [.. open.SelectMany(each => each.Weakenings)],
            Landed = [.. landed.SelectMany(each => each.Weakenings)],
            ChangedExpectations = [.. compared.ChangedExpectations.Concat(landed.SelectMany(each => each.ChangedExpectations)).Distinct()],
            NotCompared =
            [
                .. compared.NotCompared.Concat(landed.SelectMany(each => each.NotCompared)).Distinct(),
                .. mayHaveLanded && step.Compared.From.Count == 0 ? [$"what this step had in {step.BaseBranch} before its tests were first compared"] : Array.Empty<string>(),
            ],
        };
    }

    private bool IsIn(CheckStepFacts step, string commit, string later) =>
        git.Run(step.Worktree, "merge-base", "--is-ancestor", commit, later).Succeeded;

    private List<TestComparison> Since(CheckStepFacts step, IReadOnlyList<string> commits, string from) =>
        [.. commits.Where(commit => commit != from).Select(commit => Between(step, commit))];

    private TestComparison Between(CheckStepFacts step, string from)
    {
        GitResult diff = git.Run(step.Worktree, "-c", "core.quotePath=false", "diff", "--no-color", "--no-ext-diff", "--no-textconv", "--no-renames",
            "--src-prefix=a/", "--dst-prefix=b/", "--unified=1000000", from, "HEAD");

        return diff.Succeeded
            ? new TestChanges(new WholeFileDiff(diff.Output).Files, languages).Compare()
            : new TestComparison($"git could not compare it: {diff.FirstErrorLine}");
    }
}
