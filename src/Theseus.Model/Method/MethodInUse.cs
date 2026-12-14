namespace Theseus.Model.Method;

/// <summary>
/// The method files Theseus applies, read from the method it finds: the Method folder setting, else the installed plugin.
/// The copy built into Theseus is used only for a file that method does not have, or when no method is installed.
/// </summary>
public sealed class MethodInUse(MethodFolder folder, IMethodText files, BuiltInMethod builtIn)
{
    private readonly MethodPaths _paths = new();
    private volatile HeldMethodFiles? _held;

    /// <summary>The coding rules every review is given, trimmed, with this platform's line endings. Read from disk.</summary>
    public string CodingRules => Read(_paths.CodingRules).ReplaceLineEndings().Trim();

    /// <summary>The project format, <c>method/project.md</c>, as <see cref="ReadAgain"/> last read it.</summary>
    public string ProjectFormat => _held?.ProjectFormat ?? builtIn.Read(_paths.ProjectFormat);

    /// <summary>The project file a new project begins with, as <see cref="ReadAgain"/> last read it.</summary>
    public string StarterProject => _held?.StarterProject ?? builtIn.Read(_paths.StarterProject);

    /// <summary>
    /// Reads the project format and the starter from the method in use, so the window's thread takes them without touching
    /// the disk. Until the first read, they are the copies built in.
    /// </summary>
    public void ReadAgain() => _held = new HeldMethodFiles(Read(_paths.ProjectFormat), Read(_paths.StarterProject));

    private string Read(string path) =>
        folder.Find() is { } location && files.Read(location.Folder, path) is { } text
            ? text
            : builtIn.Read(path);
}
