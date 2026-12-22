using System.Text;

namespace Theseus.Model.Projects;

/// <summary>A git diff made with every line of each file as context, so both sides of each file can be read from it.</summary>
public sealed class WholeFileDiff
{
    private const string Header = "diff --git ";

    /// <summary>Reads git's output.</summary>
    public WholeFileDiff(string diff)
    {
        ArgumentNullException.ThrowIfNull(diff);

        List<TestFileChange> files = [];
        string path = string.Empty;
        StringBuilder before = new();
        StringBuilder after = new();
        bool isInFile = false;

        foreach (string line in diff.ReplaceLineEndings("\n").Split('\n'))
        {
            if (line.StartsWith(Header, StringComparison.Ordinal))
            {
                Finish();
                isInFile = false;
            }
            else if (line.StartsWith("@@", StringComparison.Ordinal))
            {
                isInFile = true;
            }
            else if (!isInFile)
            {
                path = PathIn(line) ?? path;
            }
            else if (line.Length > 0 && line[0] != '\\')
            {
                Add(line);
            }
        }

        Finish();
        Files = files;

        void Add(string line)
        {
            if (line[0] != '+')
            {
                before.Append(line, 1, line.Length - 1).Append('\n');
            }

            if (line[0] != '-')
            {
                after.Append(line, 1, line.Length - 1).Append('\n');
            }
        }

        void Finish()
        {
            if (path.Length > 0)
            {
                files.Add(new TestFileChange(path, before.ToString(), after.ToString()));
            }

            path = string.Empty;
            before.Clear();
            after.Clear();
        }
    }

    /// <summary>The files changed, each as it was and as it is; one that is not text is left out.</summary>
    public IReadOnlyList<TestFileChange> Files { get; }

    // A file added or deleted has /dev/null on one side, so its name comes from the other.
    private static string? PathIn(string line)
    {
        string? named = line.StartsWith("--- ", StringComparison.Ordinal) || line.StartsWith("+++ ", StringComparison.Ordinal)
            ? line[4..].TrimEnd('\t').Trim('"')
            : null;

        return named is { Length: > 2 } && named[1] == '/' && named[0] is 'a' or 'b' ? named[2..] : null;
    }
}
