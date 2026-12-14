namespace Theseus.Model.Method;

/// <summary>
/// The method files Theseus applies, read from the method it finds: the Method folder setting, else the installed plugin.
/// The copy built into Theseus is used only for a file that method does not have, or when no method is installed.
/// </summary>
public sealed class MethodInUse(MethodFolder folder, IMethodText files, BuiltInMethod builtIn)
{
    private readonly MethodPaths _paths = new();

    /// <summary>The coding rules every review is given, trimmed, with this platform's line endings.</summary>
    public string CodingRules => Read(_paths.CodingRules).ReplaceLineEndings().Trim();

    /// <summary>The project format, <c>method/project.md</c>.</summary>
    public string ProjectFormat => Read(_paths.ProjectFormat);

    /// <summary>The project file a new project begins with.</summary>
    public string StarterProject => Read(_paths.StarterProject);

    private string Read(string path) =>
        folder.Find() is { } location && files.Read(location.Folder, path) is { } text
            ? text
            : builtIn.Read(path);
}
