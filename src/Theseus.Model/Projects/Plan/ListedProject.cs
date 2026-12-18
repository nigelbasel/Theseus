using Theseus.Model.Primitives;

namespace Theseus.Model.Projects;

public sealed record ListedProject(ProjectId Id, string Home)
{
    /// <summary>Why its project file could not be brought in; null once it is.</summary>
    public string? NotMoved { get; init; }
}
