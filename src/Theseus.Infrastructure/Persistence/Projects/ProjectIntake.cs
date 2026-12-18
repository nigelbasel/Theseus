using System.Collections.Concurrent;
using Theseus.Model.Primitives;
using Theseus.Model.Projects;

namespace Theseus.Infrastructure.Persistence.Projects;

/// <summary>Takes a project home into the list of projects, once.</summary>
public sealed class ProjectIntake(IProjectRepository projects, IProjectImport import)
{
    private readonly ConcurrentDictionary<string, (DateTime Written, long Length)?> _triedAt = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The project in a home folder, brought in now when it has not been.</summary>
    /// <exception cref="ProjectEditRefusedException">The list of projects does not read or could not be saved.</exception>
    public ListedProject Take(string home)
    {
        if (projects.Problem is { } problem)
        {
            throw new ProjectEditRefusedException(problem);
        }

        ListedProject? listed = projects.List().FirstOrDefault(each => Same(each.Home, home));

        // One that could not be brought in is tried again only once its file has changed.
        if (listed is { NotMoved: null } || (listed is not null && _triedAt.TryGetValue(home, out (DateTime, long)? tried) && tried == Stamp(home)))
        {
            return listed;
        }

        return Returned(home) ?? BringIn(listed ?? new ListedProject(NewId(), home));
    }

    /// <summary>Brings a project in again from the file in its home, under the id it has.</summary>
    /// <exception cref="ProjectEditRefusedException">It could not be brought in or saved.</exception>
    public void TakeAgain(ListedProject project)
    {
        ArgumentNullException.ThrowIfNull(project);

        if (BringIn(project) is { NotMoved: { } reason })
        {
            throw new ProjectEditRefusedException(reason);
        }
    }

    /// <summary>Lists the project in a home folder as not moved, with why.</summary>
    public void NotMoved(string home, string reason)
    {
        ListedProject? listed = projects.List().FirstOrDefault(each => Same(each.Home, home));

        if (listed is not { NotMoved: null })
        {
            PutIf(true, (listed ?? new ListedProject(NewId(), home)) with { NotMoved = reason });
        }
    }

    private ListedProject BringIn(ListedProject project)
    {
        // Listed first, so a move that is stopped part way is taken up again under the same id.
        PutIf(projects.List().All(each => each.Id != project.Id), project with { NotMoved = "it was being brought in" });
        (DateTime Written, long Length)? tried = Stamp(project.Home);

        try
        {
            ImportedProject imported = import.Import(project.Home, project.Id);

            if (imported.Project is { } brought && !projects.Save(brought))
            {
                throw new ProjectEditRefusedException($"{brought.Name} could not be saved");
            }

            ListedProject result = project with { NotMoved = imported.Reason };
            PutIf(!projects.List().Contains(result), result);

            return result;
        }
        finally
        {
            // However it ended, the same file is not brought in again until it changes.
            _triedAt[project.Home] = tried;
        }
    }

    private void PutIf(bool isWanted, ListedProject project)
    {
        if (isWanted && !projects.Put(project))
        {
            throw new ProjectEditRefusedException("the list of projects could not be saved");
        }
    }

    // A home folder that was moved or renamed, or whose list was lost, is the project its file names.
    private ListedProject? Returned(string home)
    {
        string path = Path.Combine(home, ProjectFile.FileName);

        if (!File.Exists(path) || new ExportedProjectFile(File.ReadAllText(path)).Id is not { } id || projects.Load(id) is not { } project
            || projects.List().FirstOrDefault(each => each.Id == id) is { } other && !Same(other.Home, home) && Directory.Exists(other.Home))
        {
            return null;
        }

        ListedProject returned = new(id, home);
        project.MovedTo(Path.GetFileName(Path.TrimEndingDirectorySeparator(home)));

        return projects.Save(project) && projects.Put(returned) ? returned : throw new ProjectEditRefusedException($"{project.Name} could not be saved");
    }

    private static (DateTime Written, long Length)? Stamp(string home)
    {
        FileInfo file = new(Path.Combine(home, ProjectFile.FileName));

        return file.Exists ? (file.LastWriteTimeUtc, file.Length) : null;
    }

    private static ProjectId NewId() => new(Guid.NewGuid().ToString("N")[..12]);

    private static bool Same(string one, string other) =>
        string.Equals(Path.TrimEndingDirectorySeparator(one), Path.TrimEndingDirectorySeparator(other), StringComparison.OrdinalIgnoreCase);
}
