using System.Globalization;
using Theseus.Model.Persistence;
using Theseus.Model.Primitives;
using Theseus.Model.Projects;

namespace Theseus.Infrastructure.Persistence.Projects;

/// <summary>Writes a project out as the project file in its home folder.</summary>
public sealed class ProjectFileExport(string copies, Func<DateTimeOffset> now) : IProjectExport
{
    private const int CopiesKept = 10;

    /// <inheritdoc />
    public ProjectExportOutcome Write(ProjectId id, string home, string text)
    {
        ArgumentNullException.ThrowIfNull(id);
        string path = Path.Combine(home, ProjectFile.FileName);
        string whole = new ExportedProjectFile(text).For(id);

        try
        {
            string? found = File.Exists(path) ? SaveMoves.InThisProcess.Read(path, () => File.ReadAllText(path)) : null;

            if (found is not null && string.Equals(found.Replace("\r\n", "\n", StringComparison.Ordinal), whole, StringComparison.Ordinal))
            {
                return ProjectExportOutcome.Unchanged;
            }

            string? outside = found is not null && !new ExportedProjectFile(found).IsAsWritten && !IsTheOriginal(id, found) ? found : null;

            if (outside is not null)
            {
                Keep(id, outside);
            }

            AtomicFile.WriteAllText(path, whole);

            return outside is not null ? ProjectExportOutcome.WrittenOverAnOutsideChange : ProjectExportOutcome.Written;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return ProjectExportOutcome.Failed;
        }
    }

    private bool IsTheOriginal(ProjectId id, string found)
    {
        return Directory.Exists(copies)
               && Directory.GetFiles(copies, $"{id}.imported*.md").Any(original => string.Equals(File.ReadAllText(original), found, StringComparison.Ordinal));
    }

    private void Keep(ProjectId id, string found)
    {
        string time = now().UtcDateTime.ToString("yyyyMMdd-HHmmssfff", CultureInfo.InvariantCulture);
        Directory.CreateDirectory(copies);
        File.WriteAllText(Path.Combine(copies, $"{id}.outside-{time}.md"), found);

        foreach (string old in Directory.GetFiles(copies, $"{id}.outside-*.md").OrderDescending(StringComparer.Ordinal).Skip(CopiesKept))
        {
            File.Delete(old);
        }
    }
}
