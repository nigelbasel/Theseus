using Theseus.App.Services;
using Theseus.Model.Domain;
using Theseus.Model.Questions;
using Theseus.Model.Settings;
using Theseus.Model.Sessions;
using Theseus.Model.Stopping;
using TranscriptTail = Theseus.Model.Questions.TranscriptTail;

namespace Theseus.App.ViewModels;

/// <summary>
/// What the files of the cards' sessions say: the question and the prompt each has open, whether a stop waits for it, and
/// of an idle one, whether its turn ended on a network error and when it last wrote a scenario; and the stops asked for
/// and handed out, with the settings that say which cards are held.
/// Read ahead off the window's thread; a session that was not is read when it is asked for.
/// </summary>
public sealed class SessionFiles
{
    private readonly ShellStores _stores;
    private readonly ISettingsStore _settings;
    private readonly string _claudeProjects;
    private readonly Action<Exception> _unreadable;
    private readonly Dictionary<string, OwnerQuestion?> _questions = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, PermissionPrompt?> _prompts = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, bool> _stops = new(StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, DateTimeOffset?> _transportErrors = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DateTimeOffset?> _scenarios = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DateTimeOffset?> _handoffsWritten = new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyList<PendingStopRequest>? _handed;
    private IReadOnlyList<PendingStopRequest>? _pending;
    private TheseusSettings? _settingsRead;

    public SessionFiles(ShellStores stores, ISettingsStore settings, string claudeProjects, Action<Exception> unreadable)
    {
        _stores = stores;
        _settings = settings;
        _claudeProjects = claudeProjects;
        _unreadable = unreadable;
    }

    /// <summary>Removes what no session needs any more, then reads the files of <paramref name="onCards"/>, the cards' last sessions.</summary>
    public SessionFiles SweptAndRead(IReadOnlyList<CardSession> onCards, IReadOnlyList<LiveSession> live, DateTimeOffset now)
    {
        _stores.Questions.RemoveExcept(live.Select(session => session.SessionId), now.AddMinutes(-10), keepAsked: onCards.Select(card => card.SessionId));
        _stores.Prompts.RemoveExcept(live
            .Where(session => string.Equals(session.Status, "waiting", StringComparison.OrdinalIgnoreCase))
            .Select(session => session.SessionId), now);
        HashSet<string> running = new(live.Select(session => session.SessionId), StringComparer.OrdinalIgnoreCase);

        foreach (string session in onCards.Select(card => card.SessionId))
        {
            _questions[session] = _stores.Questions.Read(session);

            if (running.Contains(session))
            {
                _prompts[session] = _stores.Prompts.Read(session);
                _stops[session] = _stores.StopRequests.Waiting(session) is not null;
            }
        }

        return AndIdle(onCards, live);
    }

    /// <summary>Reads what only an idle session's files say.</summary>
    public SessionFiles AndIdle(IReadOnlyList<CardSession> onCards, IReadOnlyList<LiveSession> live)
    {
        HashSet<string> idle = new(live.Where(session => string.Equals(session.Status, "idle", StringComparison.OrdinalIgnoreCase))
            .Select(session => session.SessionId), StringComparer.OrdinalIgnoreCase);

        foreach (CardSession card in onCards.Where(card => idle.Contains(card.SessionId)))
        {
            if (card.IsUnattended)
            {
                _transportErrors[card.SessionId] = TransportErrorNow(card.SessionId);
            }

            _scenarios[card.Workstream.Key] = LastScenarioOf(card.Workstream);
        }

        _handed = _stores.StopRequests.Handed();
        _pending = _stores.StopRequests.Pending();
        _settingsRead = _settings.Read();

        foreach (string handoff in _handed.Select(request => request.HandoffPath).OfType<string>())
        {
            _handoffsWritten[handoff] = StopTiming.HandoffWrittenUtc(handoff);
        }

        return this;
    }

    /// <summary>The stops handed to sessions and not yet finished with.</summary>
    public IReadOnlyList<PendingStopRequest> Handed => _handed ?? _stores.StopRequests.Handed();

    /// <summary>The stops asked for and not yet handed over.</summary>
    public IReadOnlyList<PendingStopRequest> Pending => _pending ?? _stores.StopRequests.Pending();

    public TheseusSettings Settings => _settingsRead ?? _settings.Read();

    /// <summary>Finishes with the stop handed to <paramref name="session"/>, here as well as on disk; whether it was there.</summary>
    public bool Retire(string session)
    {
        _handed = _handed?.Where(request => !string.Equals(request.SessionId, session, StringComparison.OrdinalIgnoreCase)).ToList();

        return _stores.StopRequests.Retire(session);
    }

    /// <summary>When the handoff a stop names was last written, or null.</summary>
    public DateTimeOffset? HandoffWritten(string? path) =>
        path is not null && _handoffsWritten.TryGetValue(path, out DateTimeOffset? read) ? read : StopTiming.HandoffWrittenUtc(path);

    /// <summary>When the session's turn ended on a network error, or null.</summary>
    public DateTimeOffset? TransportErrorOf(string session) =>
        _transportErrors.TryGetValue(session, out DateTimeOffset? read) ? read : TransportErrorNow(session);

    /// <summary>The same, read from the transcript as it is now.</summary>
    public DateTimeOffset? TransportErrorNow(string session) =>
        TransportError.EndedOn(TranscriptTail.Read(TranscriptLocator.Find(session, _claudeProjects)));

    /// <summary>When a scenario writer last wrote a scenario, or null; null for any other card.</summary>
    public DateTimeOffset? ScenariosWrittenBy(Workstream workstream) =>
        _scenarios.TryGetValue(workstream.Key, out DateTimeOffset? read) ? read : LastScenarioOf(workstream);

    private DateTimeOffset? LastScenarioOf(Workstream workstream) => workstream.Role == WorkstreamRole.ScenarioWriter
        ? new ScenarioFolder(workstream.WorkingDirectory, _unreadable).LastWrittenUtc()
        : null;

    public OwnerQuestion? QuestionOf(string? session) => session is null ? null
        : _questions.TryGetValue(session, out OwnerQuestion? read) ? read : _stores.Questions.Read(session);

    public PermissionPrompt? PromptOf(string? session) => session is null ? null
        : _prompts.TryGetValue(session, out PermissionPrompt? read) ? read : _stores.Prompts.Read(session);

    public bool StopWaitsFor(string? session) => session is not null
        && (_stops.TryGetValue(session, out bool read) ? read : _stores.StopRequests.Waiting(session) is not null);
}
