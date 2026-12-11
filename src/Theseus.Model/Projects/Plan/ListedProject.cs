using Theseus.Model.Primitives;

namespace Theseus.Model.Projects;

/// <summary>A project in the list of them.</summary>
/// <param name="Id">Its id.</param>
/// <param name="Home">Its home folder.</param>
public sealed record ListedProject(ProjectId Id, string Home)
{
    /// <summary>Why its project file could not be brought in; null once it is.</summary>
    public string? NotMoved { get; init; }
}
