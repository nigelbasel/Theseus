namespace Theseus.Model.Projects;

/// <summary>A card that works on an objective.</summary>
/// <param name="Id">Its id in the project.</param>
/// <param name="Card">The card, as the plan names it.</param>
/// <param name="Slug">The folder its records are in.</param>
/// <param name="Branch">Its branch, or none.</param>
/// <param name="Repos">The repos it changes.</param>
public sealed record Member(string Id, string Card, string Slug, string Branch, string Repos)
{
    /// <summary>What it does.</summary>
    public string? What { get; init; }
}
