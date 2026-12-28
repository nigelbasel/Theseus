using Theseus.Model.Worktrees;

namespace Theseus.Tests.Projects;

/// <summary>A git whose every branch is on the server too, merged into the primary or not, and which records what is deleted.</summary>
internal sealed class MergedGitServer : IGit, IDisposable
{
    private const string Tip = "0123456789abcdef0123456789abcdef01234567";

    private readonly string _root = Path.Combine(Path.GetTempPath(), $"theseus-merged-{Guid.NewGuid():N}");

    public bool IsMerged { get; set; } = true;

    public bool RefusesDeletion { get; set; }

    public bool IsUnreadable { get; set; }

    public bool HasLocalBranch { get; set; } = true;

    /// <summary>The one repo that is not merged, or refuses a deletion, as the settings above say; null for every repo.</summary>
    public string? OnlyIn { get; set; }

    /// <summary>A worktree the branch is checked out in, or null for none.</summary>
    public string? Worktree { get; set; }

    /// <summary>The repos whose branch has gone, in the clone and on the server.</summary>
    public HashSet<string> Gone { get; } = [];

    public int Asked { get; private set; }

    public List<string> Deleted { get; } = [];

    /// <summary>A folder that has a branch checked out, as its HEAD says.</summary>
    public string FolderOn(string branch, string repo = "one")
    {
        string folder = Path.Combine(_root, $"{branch.Replace('/', '-')}-{repo}");
        Directory.CreateDirectory(Path.Combine(folder, ".git"));
        File.WriteAllText(Path.Combine(folder, ".git", "HEAD"), $"ref: refs/heads/{branch}");

        return folder;
    }

    public GitResult Run(string workingDirectory, params string[] arguments)
    {
        Asked++;

        if (arguments.Contains("update-ref"))
        {
            Deleted.Add(arguments[2]["refs/heads/".Length..]);
        }

        string clone = workingDirectory.EndsWith("-clone", StringComparison.Ordinal) ? workingDirectory : $"{workingDirectory}-clone";
        bool isOdd = OnlyIn is null || clone.EndsWith($"-{OnlyIn}-clone", StringComparison.Ordinal);

        bool isGone = Gone.Any(repo => clone.EndsWith($"-{repo}-clone", StringComparison.Ordinal));

        return arguments switch
        {
            ["worktree", "list", ..] => Said($"worktree {clone}\nbranch refs/heads/main\n"
                + (Worktree is null ? string.Empty : $"\nworktree {Worktree}\nbranch refs/heads/owner/piece\n")),
            [.., "push", _, "origin", _] when RefusesDeletion && isOdd => new GitResult(1, string.Empty, "refused"),
            ["rev-parse", ..] => HasLocalBranch && !isGone ? Said(Tip) : new GitResult(1, string.Empty, string.Empty),
            [.., "ls-remote", "--symref", "origin", _, _, "HEAD"] when IsUnreadable => new GitResult(128, string.Empty, "unreachable"),
            [.., "origin", _, string primary, "HEAD"] when isGone => Said($"{Tip}\t{primary}\n"),
            [.., "origin", string branch, string primary, "HEAD"] => Said($"{Tip}\t{branch}\n{Tip}\t{primary}\n"),
            ["merge-base", ..] => IsMerged || !isOdd ? Said(string.Empty) : new GitResult(1, string.Empty, string.Empty),
            _ => Said(string.Empty),
        };
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private static GitResult Said(string output) => new(0, output, string.Empty);
}
