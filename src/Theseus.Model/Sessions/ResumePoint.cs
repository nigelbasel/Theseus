using Theseus.Model.Abstractions;

namespace Theseus.Model.Sessions;

/// <summary>The session a card's plan file resumes.</summary>
public sealed class ResumePoint(ISessionPlanFiles plans)
{
    /// <summary>The session the card resumes, or null.</summary>
    public string? Session(string key) => plans.TryRead(key)?.ResumeSessionId;

    /// <summary>
    /// Records <paramref name="sessionId"/> in the card's plan; why its file could not be written, or null. The card resumes
    /// that session either way: it is already running.
    /// </summary>
    public string? Remember(string key, string sessionId) =>
        plans.UpdateOrKeep(key, plan => plan with { ResumeSessionId = sessionId }) is { } unwritten
            ? $"Its plan file could not be updated with its new session, so Theseus will try again: {unwritten.Message}"
            : null;
}
