using Theseus.Model.Stopping;

namespace Theseus.App.ViewModels;

/// <summary>What the board says after a press of Stop.</summary>
/// <param name="stopped">What came of it for each session.</param>
/// <param name="isHeldBack">Whether a session's stop was held back when the board opened, so closes only once it is agreed to.</param>
/// <param name="stateOf">Where a stop handed over before has got to.</param>
public sealed class StopNotice(IReadOnlyList<StoppedSession> stopped, Func<string, bool> isHeldBack, Func<StoppedSession, StopState?> stateOf)
{
    /// <summary>The notice.</summary>
    public string Text(TimeZoneInfo zone)
    {
        List<StoppedSession> handed = [.. stopped.Where(session => session.Result == StopResult.AlreadyHanded)];
        List<StoppedSession> held = [.. handed.Where(session => isHeldBack(session.Step.SessionId))];

        // Its last /exit did not land, so promising a close would be wrong: say what its card says.
        List<(string Title, StopState State)> stuck = [.. from session in handed.Except(held)
            let state = stateOf(session)
            where SecondPressNotice.IsStuck(state)
            select (session.Step.Title, state)];
        List<StoppedSession> failed = [.. stopped.Where(session => session.Result == StopResult.Failed)];
        StopsInMotion motion = new(Count(StopResult.Asked), Count(StopResult.WaitsOnTheUser), Count(StopResult.NotReached),
            Count(StopResult.BlockedByElevation), Count(StopResult.Interrupted),
            Count(StopResult.Ending) + handed.Count - held.Count - stuck.Count, held.Count);
        bool othersDescribed = stuck.Count + failed.Count < stopped.Count;

        return string.Join(" ",
        [
            .. failed.Select(session => $"{session.Step.Title} was not asked to stop: {session.Failure}"),
            .. stuck.Count > 0 || othersDescribed ? [SecondPressNotice.For(stuck, motion.Text, othersDescribed, zone)] : Array.Empty<string>(),
        ]);
    }

    private int Count(StopResult result) => stopped.Count(session => session.Result == result);
}
