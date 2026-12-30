using Theseus.Infrastructure.Persistence.Projects;
using Theseus.Model.Diagnostics;
using Theseus.Model.Projects;

namespace Theseus.Tests.Projects;

/// <summary>
/// Project files read and changed as they stand on disk, so a test of a view or a tool can write the plan it needs as
/// text. The real store is tested by its own tests.
/// </summary>
public sealed class ProjectFilesOnDisk : IProjectReadings
{
    private readonly WorkstreamRecordsFolder _records = new();

    /// <inheritdoc />
    public IReadOnlyList<ProjectFileReading> ReadAll(string? projectsFolder)
    {
        string folder = ProjectsFolderPath.Normalize(projectsFolder);

        if (folder.Length == 0)
        {
            return [];
        }

        try
        {
            if (!Directory.Exists(folder))
            {
                return [Unreadable(folder, "the projects folder does not exist")];
            }

            return [.. Directory.EnumerateDirectories(folder)
                .Where(home => File.Exists(Path.Combine(home, ProjectFile.FileName)))
                .Order(StringComparer.OrdinalIgnoreCase)
                .Select(ReadProjectSafely)];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return [Unreadable(folder, $"the projects folder could not be read: {exception.Message}")];
        }
    }

    /// <inheritdoc />
    public ProjectFileReading? Read(string projectsFolder, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        string home = Path.Combine(ProjectsFolderPath.Normalize(projectsFolder), name);

        return File.Exists(Path.Combine(home, ProjectFile.FileName)) ? ReadProjectSafely(home) : null;
    }

    /// <inheritdoc />
    public bool IsCurrent(ProjectFileReading reading)
    {
        ArgumentNullException.ThrowIfNull(reading);

        try
        {
            return reading is { Folder: { } home, Text: { } read }
                   && string.Equals(File.ReadAllText(Path.Combine(home, ProjectFile.FileName)), read, StringComparison.Ordinal);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <inheritdoc />
    public ProjectFileReading Change(ProjectFileReading reading, Action<Project> change)
    {
        ArgumentNullException.ThrowIfNull(reading);
        ArgumentNullException.ThrowIfNull(change);
        string path = Path.Combine(reading.Folder!, ProjectFile.FileName);
        string text = new PlanText(reading.Name, File.ReadAllText(path)).After(change);
        File.WriteAllText(path, text);

        return ProjectFileReader.Read(reading.Name, text) with { Folder = reading.Folder, Text = text, Artefacts = reading.Artefacts };
    }

    /// <inheritdoc />
    public IReadOnlySet<string> ActiveCards { get; set; } = new HashSet<string>();

    /// <summary>The projects asked to go back to a backup or be brought in again; there is no store here to do it in.</summary>
    public List<string> Recovered { get; } = [];

    /// <inheritdoc />
    public void RestoreBackup(ProjectFileReading reading) => Recovered.Add(reading.Name);

    /// <inheritdoc />
    public void ImportAgain(ProjectFileReading reading) => Recovered.Add(reading.Name);

    // Reading runs whenever the folder changes; nothing it meets in one project may take the board down with it.
    private ProjectFileReading ReadProjectSafely(string home)
    {
        try
        {
            return ReadProject(home);
        }
        catch (Exception exception)
        {
            TheseusLog.Error(exception, "Reading the project in {Folder} failed", home);

            return Unreadable(home, $"could not be read: {exception.Message}");
        }
    }

    private ProjectFileReading ReadProject(string home)
    {
        string name = FolderName(home);
        string text = File.ReadAllText(Path.Combine(home, ProjectFile.FileName));
        ProjectFileReading reading = ProjectFileReader.Read(name, text) with { Folder = home, Text = text };

        if (reading.File is not { } file)
        {
            return reading;
        }

        Dictionary<string, WorkstreamArtefacts> artefacts = new Dictionary<string, WorkstreamArtefacts>(StringComparer.OrdinalIgnoreCase);

        foreach (ProjectWorkstreamRow row in file.Workstreams)
        {
            try
            {
                artefacts[row.Slug] = _records.Read(home, file, row.Slug);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // One slug's failure leaves that slug unread, never the project or the board.
                TheseusLog.Error(exception, "Reading the records of {Slug} in {Project} failed", row.Slug, name);
                artefacts[row.Slug] = WorkstreamArtefacts.NotStarted(row.Slug);
            }
        }

        return reading with { Artefacts = artefacts };
    }

    private static ProjectFileReading Unreadable(string folder, string reason) =>
        ProjectFileReading.Unreadable(FolderName(folder), reason) with { Folder = folder };

    private static string FolderName(string folder) => Path.GetFileName(folder.TrimEnd('\\', '/'));
}
