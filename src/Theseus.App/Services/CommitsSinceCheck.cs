using System.Globalization;
using Theseus.Model.Worktrees;

namespace Theseus.App.Services;

/// <summary>How many commits of its own a step's worktree has had since one that was checked, merges and what they bring left out. Runs git, so it is used off the window's thread.</summary>
/// <param name="git">Git.</param>
/// <param name="codeOf">A building card's own git worktree, by key, or null when it has none.</param>
public sealed class CommitsSinceCheck(IGit git, Func<string, string?> codeOf)
{
    /// <summary>The count, or null when the worktree or the commit cannot be read.</summary>
    public int? Of(string builder, string commit)
    {
        // The commit is what a check card wrote, so it reaches git only when it can be nothing but a commit.
        if (commit.Length == 0 || !commit.All(char.IsAsciiHexDigit) || codeOf(builder) is not { } folder)
        {
            return null;
        }

        GitResult counted = git.Run(folder, "rev-list", "--count", "--first-parent", "--no-merges", $"{commit}..HEAD");

        return counted.Succeeded && int.TryParse(counted.Output.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int count) ? count : null;
    }
}
