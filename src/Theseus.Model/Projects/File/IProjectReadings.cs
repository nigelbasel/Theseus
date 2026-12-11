namespace Theseus.Model.Projects;

/// <summary>Every project as the board reads it, and the one way to change one.</summary>
public interface IProjectReadings
{
    /// <summary>The cards at work now, which objectives' states depend on.</summary>
    IReadOnlySet<string> ActiveCards { get; set; }

    /// <summary>Every project in the projects folder; empty when none is set.</summary>
    IReadOnlyList<ProjectFileReading> ReadAll(string? projectsFolder);

    /// <summary>One project, or null when it has gone.</summary>
    ProjectFileReading? Read(string projectsFolder, string name);

    /// <summary>Whether a project is still as it was read.</summary>
    bool IsCurrent(ProjectFileReading reading);

    /// <summary>Changes a project and keeps it, or refuses; the project as it is then.</summary>
    /// <exception cref="ProjectEditRefusedException">The change was refused, or could not be kept.</exception>
    ProjectFileReading Change(ProjectFileReading reading, Action<Project> change);

    /// <summary>Goes back to a project's plan as it was saved before the last time.</summary>
    /// <exception cref="ProjectEditRefusedException">There is no such plan that reads.</exception>
    void RestoreBackup(ProjectFileReading reading);

    /// <summary>Brings a project in again from its project file, in place of a plan that does not read.</summary>
    /// <exception cref="ProjectEditRefusedException">The file could not be brought in.</exception>
    void ImportAgain(ProjectFileReading reading);
}
