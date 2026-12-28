namespace Theseus.Model.Projects;

/// <summary>The text of a spec as the owner accepted it.</summary>
/// <param name="Project">The project's name.</param>
/// <param name="Slug">The workstream's slug.</param>
/// <param name="ContentHash">The text's <see cref="SpecIdentity"/>.</param>
/// <param name="Text">The text.</param>
public sealed record AcceptedSpecText(string Project, string Slug, string ContentHash, string Text);
