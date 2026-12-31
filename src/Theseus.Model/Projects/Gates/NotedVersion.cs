namespace Theseus.Model.Projects;

/// <summary>The notes made on one version of a document.</summary>
/// <param name="Version">The version, by its text.</param>
/// <param name="Notes">The notes, in the order they were made.</param>
public sealed record NotedVersion(string Version, IReadOnlyList<PassageNote> Notes);
