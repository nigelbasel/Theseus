namespace Theseus.Model.Projects;

public sealed record ProjectList(IReadOnlyList<ListedProject> Projects)
{
    public int SchemaVersion { get; init; } = 1;
}
