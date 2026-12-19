using System.Text;
using Theseus.Infrastructure.Formats.Projects;
using Theseus.Model.Primitives;
using Theseus.Model.Projects;

namespace Theseus.Infrastructure.Persistence.Projects;

/// <summary>Brings a project in from its project file, keeping the file as it was and checking nothing was lost.</summary>
public sealed class ProjectFileImport(string copies, Func<DateTimeOffset> now) : IProjectImport
{
    /// <inheritdoc />
    public ImportedProject Import(string home, ProjectId id)
    {
        ArgumentNullException.ThrowIfNull(home);

        try
        {
            string path = Path.Combine(home, ProjectFile.FileName);
            byte[] bytes = File.ReadAllBytes(path);
            ExportedProjectFile found = new(Text(bytes));
            string text = found.Body;
            ProjectMarkdownImport import = new(Path.GetFileName(Path.TrimEndingDirectorySeparator(home)), text);
            Project project = import.As(id);

            if (new ImportCheck(text, project).Problem is { } problem)
            {
                return new ImportedProject(problem);
            }

            if (found.Id is null)
            {
                Keep(id, bytes);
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
        catch (DecoderFallbackException)
        {
            return new ImportedProject($"{ProjectFile.FileName} is not plain UTF-8 text");
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return new ImportedProject($"Theseus could not bring it in ({exception.GetType().Name}): {exception.Message}");
        }
    }

    private static string Text(byte[] bytes)
    {
        using StreamReader reader = new(new MemoryStream(bytes), new UTF8Encoding(false, throwOnInvalidBytes: true));

        return reader.ReadToEnd();
    }

    // Every file a project was brought in from is kept as it was, the first under the plain name.
    private void Keep(ProjectId id, byte[] bytes)
    {
        string[] kept = Directory.Exists(copies) ? Directory.GetFiles(copies, $"{id}.imported*.md") : [];

        if (kept.Any(file => File.ReadAllBytes(file).AsSpan().SequenceEqual(bytes)))
        {
            return;
        }

        string path = Path.Combine(copies, kept.Length == 0 ? $"{id}.imported.md" : $"{id}.imported-{kept.Length + 1}.md");
        Directory.CreateDirectory(copies);
        File.WriteAllBytes($"{path}.new", bytes);
        File.Move($"{path}.new", path, overwrite: true);
    }
}
