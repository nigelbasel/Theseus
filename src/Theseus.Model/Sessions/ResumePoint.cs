using Theseus.Model.Abstractions;

namespace Theseus.Model.Sessions;

/// <summary>The session a card's plan file resumes. It reads and writes the file, so it runs on any thread.</summary>
public sealed class ResumePoint(ISessionPlanFiles plans)
{
    /// <summary>Records <paramref name="sessionId"/> as the session the card's plan resumes; nothing when it is null.</summary>
    public void Remember(string key, string? sessionId)
    {
        if (sessionId is not null && plans.TryRead(key) is { } plan)
        {
            plans.Write(key, plan with { ResumeSessionId = sessionId });
        }
    }
}
