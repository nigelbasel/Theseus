namespace Theseus.Model.Projects;

/// <summary>What bringing a project in gave: the project, or why not.</summary>
public sealed record ImportedProject
{
    public ImportedProject(Project project) => Project = project;

    public ImportedProject(string reason) => Reason = reason;

    /// <summary>The project; null when it could not be brought in.</summary>
    public Project? Project { get; }

    /// <summary>Why not; null when it was.</summary>
    public string? Reason { get; }
}
