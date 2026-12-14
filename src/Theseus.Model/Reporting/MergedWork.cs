using Theseus.Model.Repos;
using Theseus.Model.Worktrees;

namespace Theseus.Model.Reporting;

public sealed record MergedWork(IReadOnlyList<string> Folders, string Branch, string Primary)
{
    public static readonly TimeSpan Patience = TimeSpan.FromMinutes(5);

    public const string RemindText =
        "Your work is merged but not reported, so it still looks open. Write your report and call report_back now, or carry "
        + "on if there is more to do first.";

    public DateTimeOffset? LastCommitUtc(IGit git)
    {
        ArgumentNullException.ThrowIfNull(git);
        DateTimeOffset? last = null;

        foreach (string folder in Folders.Where(folder => GitBranchReader.Read(folder) == Branch))
        {
            List<DateTimeOffset> commits = [.. BranchReflog.Read(git, folder, Branch)
                .Where(entry => entry.Kind == BranchReflogKind.Commit).Select(entry => entry.At)];

            if (commits.Count == 0)
            {
                continue;
            }

            if (!git.Run(folder, "merge-base", "--is-ancestor", $"refs/heads/{Branch}", $"refs/remotes/origin/{Primary}").Succeeded)
            {
                return null;
            }

            DateTimeOffset newest = commits.Max();
            last = last > newest ? last : newest;
        }

        return last;
    }
}
