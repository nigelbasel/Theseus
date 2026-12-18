using Theseus.Model.Primitives;

namespace Theseus.Model.Projects;

/// <summary>The projects Theseus keeps.</summary>
public interface IProjectRepository
{
    /// <summary>Why the list of projects cannot be used; null when it can.</summary>
    string? Problem { get; }

    IReadOnlyList<ListedProject> List();

    /// <summary>Puts a project in the list, in place of the one with its id; whether the list was saved.</summary>
    bool Put(ListedProject project);

    Project? Load(ProjectId id);

    /// <summary>Keeps a project's plan; whether it was saved.</summary>
    bool Save(Project project);

    /// <summary>Reads a project's stored plan afresh the next time it is loaded, if its file has changed since it was read.</summary>
    void Reopen(ProjectId id);

    /// <summary>Moves a plan that does not read out of the way, keeping it and the last good backup; whether it could.</summary>
    bool SetAside(ProjectId id);

    /// <summary>Whether the plan last saved but one reads, and can be gone back to.</summary>
    bool HasBackup(ProjectId id);

    /// <summary>Goes back to the plan last saved but one; whether it could.</summary>
    bool RestoreBackup(ProjectId id);
}
