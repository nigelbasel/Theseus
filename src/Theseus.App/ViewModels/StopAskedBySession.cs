using Theseus.Model.Stopping;

namespace Theseus.App.ViewModels;

/// <summary>What came of a session's asking another to stop.</summary>
/// <param name="Asked">The session, when a request was written for it.</param>
/// <param name="Refusal">Why it could not be asked, or null.</param>
public sealed record StopAskedBySession(IReadOnlyList<StopStep> Asked, string? Refusal);
