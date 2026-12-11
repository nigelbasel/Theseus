namespace Theseus.Model.Projects;

/// <summary>Every project Theseus knows.</summary>
/// <param name="Projects">The projects.</param>
public sealed record ProjectList(IReadOnlyList<ListedProject> Projects)
{
    /// <summary>The shape of this record.</summary>
    public int SchemaVersion { get; init; } = 1;
}
