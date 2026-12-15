using Theseus.Model.Primitives;

namespace Theseus.Model.Projects;

/// <summary>The projects Theseus keeps.</summary>
public interface IProjectRepository
{
    /// <summary>Why the list of projects cannot be used; null when it can.</summary>
    string? Problem { get; }

    /// <summary>Every project in the list.</summary>
    IReadOnlyList<ListedProject> List();

    /// <summary>Puts a project in the list, in place of the one with its id; whether the list was saved.</summary>
    bool Put(ListedProject project);

    /// <summary>A project's plan, or null when it does not read.</summary>
    Project? Load(ProjectId id);

    /// <summary>Keeps a project's plan; whether it was saved.</summary>
    bool Save(Project project);

    /// <summary>Reads a project's stored plan afresh the next time it is loaded.</summary>
    void Reopen(ProjectId id);

    /// <summary>Whether the plan last saved but one reads, and can be gone back to.</summary>
    bool HasBackup(ProjectId id);

    /// <summary>Goes back to the plan last saved but one; whether it could.</summary>
    bool RestoreBackup(ProjectId id);
}
