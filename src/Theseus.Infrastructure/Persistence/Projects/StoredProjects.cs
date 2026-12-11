using Theseus.Infrastructure.Formats.Projects;
using Theseus.Model.Diagnostics;
using Theseus.Model.Primitives;
using Theseus.Model.Projects;

namespace Theseus.Infrastructure.Persistence.Projects;

/// <summary>
/// The projects as the board reads them: each plan from Theseus's own store, with the records in its home folder. A read
/// also writes out any project whose file is not as it should be.
/// </summary>
public sealed class StoredProjects(IProjectRepository projects, ProjectIntake intake, IProjectExport export, Func<DateTimeOffset> now) : IProjectReadings
{
    private readonly Lock _gate = new();
    private readonly WorkstreamRecordsFolder _records = new();
    private volatile IReadOnlySet<string> _activeCards = new HashSet<string>();

    /// <inheritdoc />
    public IReadOnlySet<string> ActiveCards
    {
        get => _activeCards;
        set => _activeCards = value;
    }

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
            return Directory.Exists(folder)
                ? [.. Directory.EnumerateDirectories(folder).Where(IsProject).Order(StringComparer.OrdinalIgnoreCase).Select(ReadSafely)]
                : [Unreadable(folder, "the projects folder does not exist")];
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

        return Directory.Exists(home) && IsProject(home) ? ReadSafely(home) : null;
    }

    /// <inheritdoc />
    public bool IsCurrent(ProjectFileReading reading)
    {
        ArgumentNullException.ThrowIfNull(reading);

        return reading is { Folder: { } home, Text: { } text } && Listed(home) is { NotMoved: null } listed
               && projects.Load(listed.Id) is { } project && string.Equals(Markdown().Render(project.State), text, StringComparison.Ordinal);
    }

    /// <inheritdoc />
    public ProjectFileReading Change(ProjectFileReading reading, Action<Project> change)
    {
        ArgumentNullException.ThrowIfNull(reading);
        ArgumentNullException.ThrowIfNull(change);

        if (reading.Folder is not { } home || Listed(home) is not { NotMoved: null } listed)
        {
            throw new ProjectEditRefusedException($"{reading.Name} is not one of Theseus's projects");
        }

        lock (_gate)
        {
            Project project = projects.Load(listed.Id) ?? throw new ProjectEditRefusedException($"{reading.Name}'s plan does not read");
            ProjectState before = project.State;
            project.Begin(Project.Owner, now());
            change(project);

            if (ReferenceEquals(project.State, before))
            {
                return reading;
            }

            ProjectFileReading changed = Reading(home, project);

            if (!projects.Save(project))
            {
                throw new ProjectEditRefusedException($"{reading.Name} could not be saved, so nothing was changed");
            }

            WriteOut(home, project, changed.Text!);

            return changed with { Artefacts = reading.Artefacts };
        }
    }

    /// <inheritdoc />
    public void RestoreBackup(ProjectFileReading reading)
    {
        ArgumentNullException.ThrowIfNull(reading);

        lock (_gate)
        {
            if (!projects.RestoreBackup(Required(reading).Id))
            {
                throw new ProjectEditRefusedException($"there is no earlier plan of {reading.Name} that reads");
            }
        }
    }

    /// <inheritdoc />
    public void ImportAgain(ProjectFileReading reading)
    {
        ArgumentNullException.ThrowIfNull(reading);

        lock (_gate)
        {
            intake.TakeAgain(Required(reading));
        }
    }

    private ListedProject Required(ProjectFileReading reading) => reading.Folder is { } home && Listed(home) is { } listed
        ? listed
        : throw new ProjectEditRefusedException($"{reading.Name} is not one of Theseus's projects");

    private ListedProject? Listed(string home) => projects.List().FirstOrDefault(each => Same(each.Home, home));

    private bool IsProject(string home) => File.Exists(Path.Combine(home, ProjectFile.FileName)) || Listed(home) is not null;

    // Reading runs whenever the folder changes; nothing it meets in one project may take the board down with it.
    private ProjectFileReading ReadSafely(string home)
    {
        try
        {
            ProjectFileReading reading;

            lock (_gate)
            {
                reading = Read(home);
            }

            // Outside the lock: a change made on the window's thread never waits for a project's records to be read.
            return reading.File is { } file ? reading with { Artefacts = Artefacts(home, file) } : reading;
        }
        catch (ProjectEditRefusedException refused)
        {
            return NotLoaded(home, refused.Message);
        }
        catch (Exception exception)
        {
            TheseusLog.Error(exception, "Reading the project in {Folder} failed", home);

            return NotLoaded(home, $"could not be read: {exception.Message}");
        }
    }

    private ProjectFileReading Read(string home)
    {
        ListedProject listed = intake.Take(home);

        if (listed.NotMoved is { } reason)
        {
            return NotMoved(home, reason);
        }

        if (projects.Load(listed.Id) is not { } project)
        {
            // Read afresh next time, so a file someone has mended needs no restart.
            projects.Reopen(listed.Id);

            return NotLoaded(home, "its stored file is damaged");
        }

        ProjectFileReading reading = Reading(home, project);
        WriteOut(home, project, reading.Text!);

        return reading;
    }

    private ProjectFileReading Reading(string home, Project project)
    {
        string text = Markdown().Render(project.State);

        return ProjectFileReader.Read(FolderName(home), text) with { Folder = home, Text = text };
    }

    private ProjectMarkdown Markdown() => new(new ProjectStates(_activeCards));

    private void WriteOut(string home, Project project, string text)
    {
        ProjectExportOutcome outcome = export.Write(project.Id, home, text);

        if (outcome == ProjectExportOutcome.Failed)
        {
            TheseusLog.Warning("{Project}'s {File} could not be written; it is tried again at the next read", project.Name, ProjectFile.FileName);
        }

        if (outcome != ProjectExportOutcome.WrittenOverAnOutsideChange)
        {
            return;
        }

        TheseusLog.Warning("{Project}'s {File} was changed outside Theseus; a copy was kept and it was written back", project.Name, ProjectFile.FileName);
        project.Begin("outside Theseus", now());
        project.Record(ProjectChangeKind.ChangedOutside, ProjectFile.FileName);
        projects.Save(project);
    }

    private static ProjectFileReading NotMoved(string home, string reason)
    {
        string path = Path.Combine(home, ProjectFile.FileName);
        string text = File.Exists(path) ? File.ReadAllText(path) : string.Empty;
        ProjectFileReading reading = ProjectFileReader.Read(FolderName(home), text);

        return (reading.IsReadable ? ProjectFileReading.Unreadable(FolderName(home), $"not brought into Theseus: {reason}") : reading) with
        {
            Folder = home,
            Text = text,
            Condition = ProjectCondition.NotMoved,
        };
    }

    private Dictionary<string, WorkstreamArtefacts> Artefacts(string home, ProjectFile file)
    {
        Dictionary<string, WorkstreamArtefacts> artefacts = new(StringComparer.OrdinalIgnoreCase);

        foreach (ProjectWorkstreamRow row in file.Workstreams)
        {
            try
            {
                artefacts[row.Slug] = _records.Read(home, file, row.Slug);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // One slug's failure leaves that slug unread, never the project or the board.
                TheseusLog.Error(exception, "Reading the records of {Slug} in {Project} failed", row.Slug, file.Name);
                artefacts[row.Slug] = WorkstreamArtefacts.NotStarted(row.Slug);
            }
        }

        return artefacts;
    }

    private static ProjectFileReading NotLoaded(string home, string reason) => Unreadable(home, reason) with { Condition = ProjectCondition.Unreadable };

    private static ProjectFileReading Unreadable(string folder, string reason) =>
        ProjectFileReading.Unreadable(FolderName(folder), reason) with { Folder = folder };

    private static string FolderName(string folder) => Path.GetFileName(folder.TrimEnd('\\', '/'));

    private static bool Same(string one, string other) =>
        string.Equals(Path.TrimEndingDirectorySeparator(one), Path.TrimEndingDirectorySeparator(other), StringComparison.OrdinalIgnoreCase);
}
