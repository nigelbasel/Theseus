using Theseus.Model.Primitives;
using Theseus.Model.Projects;

namespace Theseus.Infrastructure.Persistence.Projects;

/// <summary>Takes a project home into the list of projects, once.</summary>
public sealed class ProjectIntake(IProjectRepository projects, IProjectImport import)
{
    /// <summary>The project in a home folder, brought in now when it has not been.</summary>
    /// <exception cref="ProjectEditRefusedException">The list of projects does not read or could not be saved.</exception>
    public ListedProject Take(string home)
    {
        if (projects.Problem is { } problem)
        {
            throw new ProjectEditRefusedException(problem);
        }

        ListedProject? listed = projects.List().FirstOrDefault(each => Same(each.Home, home));

        return listed is { NotMoved: null } ? listed : Returned(home) ?? BringIn(listed ?? new ListedProject(NewId(), home));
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

    private ListedProject BringIn(ListedProject project)
    {
        // Listed first, so a move that is stopped part way is taken up again under the same id.
        PutIf(projects.List().All(each => each.Id != project.Id), project with { NotMoved = "it was being brought in" });
        ImportedProject imported = import.Import(project.Home, project.Id);

        if (imported.Project is { } brought && !projects.Save(brought))
        {
            throw new ProjectEditRefusedException($"{brought.Name} could not be saved");
        }

        ListedProject result = project with { NotMoved = imported.Reason };

        PutIf(!projects.List().Contains(result), result);

        return result;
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

    private static ProjectId NewId() => new(Guid.NewGuid().ToString("N")[..12]);

    private static bool Same(string one, string other) =>
        string.Equals(Path.TrimEndingDirectorySeparator(one), Path.TrimEndingDirectorySeparator(other), StringComparison.OrdinalIgnoreCase);
}
