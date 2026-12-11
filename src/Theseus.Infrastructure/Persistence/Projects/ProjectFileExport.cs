using System.Globalization;
using Theseus.Model.Diagnostics;
using Theseus.Model.Persistence;
using Theseus.Model.Primitives;
using Theseus.Model.Projects;

namespace Theseus.Infrastructure.Persistence.Projects;

/// <summary>Writes a project out as the project file in its home folder.</summary>
/// <param name="copies">The folder copies are kept in.</param>
/// <param name="now">The time.</param>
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
            string? found = File.Exists(path) ? File.ReadAllText(path) : null;

            if (found is not null && string.Equals(found.Replace("\r\n", "\n", StringComparison.Ordinal), whole, StringComparison.Ordinal))
            {
                return ProjectExportOutcome.Unchanged;
            }

            bool isOutside = found is not null && !new ExportedProjectFile(found).IsAsWritten && !IsTheOriginal(id, found);

            if (isOutside)
            {
                Keep(id, found!);
            }

            AtomicFile.WriteAllText(path, whole);

            return isOutside ? ProjectExportOutcome.WrittenOverAnOutsideChange : ProjectExportOutcome.Written;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            TheseusLog.Warning(exception, "Could not write {Path}; it is tried again at the next read", path);

            return ProjectExportOutcome.Failed;
        }
    }

    private bool IsTheOriginal(ProjectId id, string found)
    {
        string original = Path.Combine(copies, $"{id}.imported.md");

        return File.Exists(original) && string.Equals(File.ReadAllText(original), found, StringComparison.Ordinal);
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
