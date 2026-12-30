using Theseus.Model.Worktrees;

namespace Theseus.Tests.Worktrees;

/// <summary>
/// Real git repositories in a temporary folder, for the worktree tests: a bare origin per repo, and its clone at
/// <c>&lt;root&gt;\clones\github\owner\&lt;repo&gt;</c> with a commit on main. Git runs with no user hooks or signing.
/// </summary>
public sealed class ScratchRepos : IDisposable
{
    // Under a full suite's load a local push can take longer than the minute the app allows a query.
    private static readonly TimeSpan GitCap = TimeSpan.FromMinutes(5);

    private static readonly TimeSpan FolderRelease = TimeSpan.FromMinutes(1);

    public ScratchRepos()
    {
        Root = Path.Combine(Path.GetTempPath(), $"theseus-worktrees-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Root);
        Clones = Path.Combine(Root, "clones");
        Worktrees = Path.Combine(Root, "work");
        Directory.CreateDirectory(Clones);
    }

    public string Root { get; }

    public string Clones { get; }

    public string Worktrees { get; }

    public IGit Git { get; } = new GitProcess(queryCap: GitCap);

    /// <summary>Makes a repo with one commit on main, pushed to its origin, and returns its clone.</summary>
    public string Repo(string name)
    {
        string origin = Path.Combine(Root, "origins", $"{name}.git");
        Directory.CreateDirectory(origin);
        Must(origin, "init", "--bare", "-b", "main");

        string clone = Path.Combine(Clones, "github", "owner", name);
        Directory.CreateDirectory(Path.GetDirectoryName(clone)!);
        Must(Root, "clone", origin, clone);
        File.WriteAllText(Path.Combine(clone, "readme.txt"), name);
        File.WriteAllLines(Path.Combine(clone, ".gitignore"), ["bin/", "*.local.json"]);
        Commit(clone, "first");
        Must(clone, "push", "origin", "HEAD:main");
        Must(clone, "remote", "set-head", "origin", "main");

        return Path.GetFullPath(clone);
    }

    /// <summary>Pushes a new branch off main to the origin, leaving no local branch.</summary>
    public void RemoteBranch(string clone, string branch)
    {
        Must(clone, "push", "origin", $"main:refs/heads/{branch}");
        Must(clone, "fetch", "origin");
    }

    public void Commit(string folder, string message)
    {
        Must(folder, "add", "-A");
        Must(folder, "-c", "user.name=Theseus", "-c", "user.email=theseus@localhost", "-c", "commit.gpgsign=false",
            "-c", "core.hooksPath=", "commit", "-m", message);
    }

    public GitResult Must(string folder, params string[] arguments)
    {
        GitResult result = Git.Run(folder, ["-c", "core.hooksPath=", .. arguments]);

        Assert.That(result.Succeeded, Is.True, $"git {string.Join(' ', arguments)} in {folder}: {result.Error}");

        return result;
    }

    public string? Upstream(string folder, string branch)
    {
        GitResult result = Git.Run(folder, "rev-parse", "--abbrev-ref", $"{branch}@{{upstream}}");

        return result.Succeeded ? result.Output.Trim() : null;
    }

    public bool BranchExists(string clone, string branch) =>
        Git.Run(clone, "rev-parse", "--verify", "--quiet", $"refs/heads/{branch}").Succeeded;

    public void Dispose()
    {
        if (!Directory.Exists(Root))
        {
            return;
        }

        // A git stopped at its cap, or a virus scanner, can hold a file a little after the call returns.
        DateTime giveUp = DateTime.UtcNow + FolderRelease;

        while (true)
        {
            try
            {
                // Git writes its objects read-only, and one still exiting can write another.
                foreach (string file in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories))
                {
                    File.SetAttributes(file, FileAttributes.Normal);
                }

                Directory.Delete(Root, recursive: true);
                return;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException && DateTime.UtcNow < giveUp)
            {
                Thread.Sleep(TimeSpan.FromMilliseconds(250));
            }
        }
    }
}
