namespace Theseus.Model.Projects;

/// <summary>A document's notes.</summary>
/// <param name="Unsent">Those not sent yet, or null.</param>
/// <param name="Sent">Those its last send-back carried, or null.</param>
public sealed record NotedDocument(NotedVersion? Unsent = null, NotedVersion? Sent = null);
