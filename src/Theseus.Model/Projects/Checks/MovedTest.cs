namespace Theseus.Model.Projects;

/// <summary>Where a builder's note says a test Theseus found deleted is now, which the reviewer read and found asserting the same.</summary>
/// <param name="File">The test's file now, from the step's worktree.</param>
/// <param name="Test">The test's name there, with its class or its describe blocks.</param>
public sealed record MovedTest(string File, string Test)
{
    private const string ScriptTitles = " > ";
    private static readonly char[] CodeNameSeparators = ['.', ':', '/'];
    private static readonly string DeletedEnding = $": {TestWeakening.Deleted}";

    /// <summary>Why the note cannot be accepted, or null when the file is in the worktree, has a test by that name, and is not where the test was.</summary>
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

        if (!finding.Text.EndsWith(DeletedEnding, StringComparison.Ordinal))
        {
            return $"{finding.Id} is not a test Theseus found deleted, so it was not moved: only a note that it expected the wrong thing can clear it.";
        }

        if (IsWhereItWas(finding.Text[..^DeletedEnding.Length]))
        {
            return $"{finding.Id} names the test where it was. Give moved_to and test_now as where it is now.";
        }

        if (worktree.Length == 0)
        {
            return "The step has no worktree to find the moved test in, so its note cannot be accepted. Leave it out and the finding stands.";
        }

        string root = Path.GetFullPath(worktree);
        string path = Path.GetFullPath(Path.Combine(root, File));

        if (!path.StartsWith(Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            return $"{File} is not in the step's worktree. Give the test's file from the worktree's root.";
        }

        if (read(path) is not { } text)
        {
            return $"There is no {File} in the step's worktree. Read where the test is now, and give its file from the worktree's root.";
        }

        string name = LastName(Test);

        return HasWhole(text, name) ? null : $"{File} has no test named {name}. Read where the test is now, and give its name there.";
    }

    private bool IsWhereItWas(string pathAndTest)
    {
        int comma = pathAndTest.IndexOf(", ", StringComparison.Ordinal);

        return comma > 0
            && string.Equals(Plain(pathAndTest[..comma]), Plain(File), StringComparison.OrdinalIgnoreCase)
            && string.Equals(LastName(pathAndTest[(comma + 2)..]), LastName(Test), StringComparison.OrdinalIgnoreCase);
    }

    private static string Plain(string path)
    {
        string slashed = path.Trim().Replace('\\', '/');

        return slashed.StartsWith("./", StringComparison.Ordinal) ? slashed[2..] : slashed;
    }

    private static string LastName(string test) =>
        (test.Contains(ScriptTitles, StringComparison.Ordinal)
            ? test.Split(ScriptTitles, StringSplitOptions.RemoveEmptyEntries)
            : test.Split(CodeNameSeparators, StringSplitOptions.RemoveEmptyEntries)).LastOrDefault()?.Trim() ?? test;

    private static bool HasWhole(string text, string name)
    {
        for (int at = text.IndexOf(name, StringComparison.Ordinal); at >= 0; at = text.IndexOf(name, at + 1, StringComparison.Ordinal))
        {
            int after = at + name.Length;

            if ((at == 0 || !IsNamePart(text[at - 1])) && (after == text.Length || !IsNamePart(text[after])))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsNamePart(char character) => char.IsLetterOrDigit(character) || character == '_';
}
