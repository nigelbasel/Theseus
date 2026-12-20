namespace Theseus.Model.Projects;

/// <summary>A card that works on an objective.</summary>
/// <param name="Id">Its id in the project.</param>
/// <param name="Slug">The folder its records are in.</param>
public sealed record Member(string Id, string Card, string Slug, string Branch, string Repos)
{
    public string? What { get; init; }
}
