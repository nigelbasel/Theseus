using Theseus.Model.Worktrees;

namespace Theseus.Tests.Worktrees;

/// <summary>A git that answers all but one question, which it is stopped at, as one that takes too long is.</summary>
internal sealed class FailingGit(IGit git, string question) : IGit
{
    public GitResult Run(string workingDirectory, params string[] arguments) =>
        string.Join(' ', arguments).Contains(question, StringComparison.Ordinal)
            ? new GitResult(-1, string.Empty, "git took too long and was stopped")
            : git.Run(workingDirectory, arguments);
}
