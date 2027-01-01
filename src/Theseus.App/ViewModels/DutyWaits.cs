using Theseus.Model.Stopping;

namespace Theseus.App.ViewModels;

/// <summary>Which open sessions have a stop request or an instruction still waiting to be taken up, as their files say.</summary>
public sealed class DutyWaits
{
    private readonly HashSet<string> _stopping;
    private readonly HashSet<string> _told;

    /// <summary>Reads two files for each session, so it belongs off the window's thread.</summary>
    public DutyWaits(IStopRequestStore stops, IStopRequestStore tells, IReadOnlyList<string> sessions)
    {
        _stopping = WaitedFor(stops, sessions);
        _told = WaitedFor(tells, sessions);
    }

    private DutyWaits() => (_stopping, _told) = ([], []);

    /// <summary>Nothing waits.</summary>
    public static DutyWaits None { get; } = new();

    /// <summary>Whether a stop request waits for the session.</summary>
    public bool IsStopping(string session) => _stopping.Contains(session);

    /// <summary>Whether an instruction waits for the session.</summary>
    public bool IsTold(string session) => _told.Contains(session);

    private static HashSet<string> WaitedFor(IStopRequestStore store, IReadOnlyList<string> sessions) =>
        sessions.Where(session => store.Waiting(session) is not null).ToHashSet(StringComparer.OrdinalIgnoreCase);
}
