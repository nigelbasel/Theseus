using Theseus.Model.Questions;
using Theseus.Model.Sessions;

namespace Theseus.App.ViewModels;

/// <summary>
/// What the files of the cards' sessions say: the question and the prompt each has open, and whether a stop waits for it.
/// Read ahead off the window's thread; a session that was not is read when it is asked for.
/// </summary>
public sealed class SessionFiles
{
    private readonly ShellStores _stores;
    private readonly Dictionary<string, OwnerQuestion?> _questions = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, PermissionPrompt?> _prompts = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, bool> _stops = new(StringComparer.OrdinalIgnoreCase);

    public SessionFiles(ShellStores stores) => _stores = stores;

    /// <summary>Removes what no session needs any more, then reads the files of <paramref name="onCards"/>, the cards' last sessions.</summary>
    public SessionFiles SweptAndRead(IReadOnlyList<string> onCards, IReadOnlyList<LiveSession> live, DateTimeOffset now)
    {
        _stores.Questions.RemoveExcept(live.Select(session => session.SessionId), now.AddMinutes(-10), keepAsked: onCards);
        _stores.Prompts.RemoveExcept(live
            .Where(session => string.Equals(session.Status, "waiting", StringComparison.OrdinalIgnoreCase))
            .Select(session => session.SessionId), now);
        HashSet<string> running = new(live.Select(session => session.SessionId), StringComparer.OrdinalIgnoreCase);

        foreach (string session in onCards)
        {
            _questions[session] = _stores.Questions.Read(session);

            if (running.Contains(session))
            {
                _prompts[session] = _stores.Prompts.Read(session);
                _stops[session] = _stores.StopRequests.Waiting(session) is not null;
            }
        }

        return this;
    }

    public OwnerQuestion? QuestionOf(string? session) => session is null ? null
        : _questions.TryGetValue(session, out OwnerQuestion? read) ? read : _stores.Questions.Read(session);

    public PermissionPrompt? PromptOf(string? session) => session is null ? null
        : _prompts.TryGetValue(session, out PermissionPrompt? read) ? read : _stores.Prompts.Read(session);

    public bool StopWaitsFor(string? session) => session is not null
        && (_stops.TryGetValue(session, out bool read) ? read : _stores.StopRequests.Waiting(session) is not null);
}
