namespace Theseus.Model.Projects;

/// <summary>Where a builder's note says a test Theseus found deleted is now, which the reviewer read and found asserting the same.</summary>
/// <param name="File">The test's file now, from the step's worktree.</param>
/// <param name="Test">The test's name there, with its class or its describe blocks.</param>
public sealed record MovedTest(string File, string Test)
{
    private static readonly char[] NameSeparators = ['.', ' ', '>', ':', '/'];

    /// <summary>Why the note cannot be accepted, or null when the file is in the worktree and has a test by that name.</summary>
    /// <param name="finding">The weakened test the note is on.</param>
    /// <param name="worktree">The folder the step's branch is checked out in.</param>
    /// <param name="read">A file's text by its full path, or null when there is none.</param>
    public string? WhyNotThere(CheckFinding finding, string worktree, Func<string, string?> read)
    {
        ArgumentNullException.ThrowIfNull(finding);
        ArgumentNullException.ThrowIfNull(read);

        if (File.Length == 0 || Test.Length == 0)
        {
            return "A note that a test was moved names both moved_to, its file now, and test_now, its name there.";
        }

        if (finding.Text.StartsWith($"{Slashed(File)}, {Test}:", StringComparison.Ordinal))
        {
            return $"{finding.Id} names the test where it was. Give moved_to and test_now as where it is now.";
        }

        if (worktree.Length == 0)
        {
            return "The step has no worktree to find the moved test in, so its note cannot be accepted. Leave it out and the finding stands.";
        }

        string root = Path.GetFullPath(worktree);
        string path = Path.GetFullPath(Path.Combine(root, File));

        if (!path.StartsWith(Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || read(path) is not { } text)
        {
            return $"{File} is not in the step's worktree. Read where the test is now, and give its file from the worktree's root.";
        }

        string name = Test.Split(NameSeparators, StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? Test;

        return text.Contains(name, StringComparison.Ordinal)
            ? null
            : $"{File} has no test named {name}. Read where the test is now, and give its name there.";
    }

    private static string Slashed(string path) => path.Replace('\\', '/');
}
