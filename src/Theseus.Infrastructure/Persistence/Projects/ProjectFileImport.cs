using Theseus.Infrastructure.Formats.Projects;
using Theseus.Model.Primitives;
using Theseus.Model.Projects;

namespace Theseus.Infrastructure.Persistence.Projects;

/// <summary>Brings a project in from its project file, keeping the file as it was and checking nothing was lost.</summary>
/// <param name="copies">The folder originals are kept in.</param>
/// <param name="now">The time.</param>
public sealed class ProjectFileImport(string copies, Func<DateTimeOffset> now) : IProjectImport
{
    /// <inheritdoc />
    public ImportedProject Import(string home, ProjectId id)
    {
        ArgumentNullException.ThrowIfNull(home);

        try
        {
            string path = Path.Combine(home, ProjectFile.FileName);
            string text = new ExportedProjectFile(File.ReadAllText(path)).Body;
            ProjectMarkdownImport import = new(Path.GetFileName(Path.TrimEndingDirectorySeparator(home)), text);
            Project project = import.As(id);

            if (new ImportCheck(text, project).Problem is { } problem)
            {
                return new ImportedProject(problem);
            }

            string original = Path.Combine(copies, $"{id}.imported.md");
            Directory.CreateDirectory(copies);

            if (!File.Exists(original))
            {
                File.Copy(path, original);
            }

            project.Begin(Project.Owner, now());
            project.Record(ProjectChangeKind.Imported, import.MarkedDoneWithOpenCriteria is { Count: > 0 } open
                ? $"{ProjectFile.FileName}; marked Done with open criteria: {string.Join(", ", open)}"
                : ProjectFile.FileName);

            return new ImportedProject(project);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ProjectEditRefusedException)
        {
            return new ImportedProject(exception.Message);
        }
    }
}
