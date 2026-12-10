using Theseus.Model.Abstractions;

namespace Theseus.Model.Sessions;

/// <summary>The session a card's plan file resumes.</summary>
public sealed class ResumePoint(ISessionPlanFiles plans)
{
    /// <summary>
    /// Records <paramref name="sessionId"/> in the card's plan; why it could not be, or null. It never throws for the file: by
    /// then the session is running, and a start is not undone by a plan that cannot be written.
    /// </summary>
    public string? Remember(string key, string sessionId)
    {
        try
        {
            plans.Update(key, plan => plan with { ResumeSessionId = sessionId });

            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return $"Its plan file could not be updated with its new session: {exception.Message}";
        }
    }
}
