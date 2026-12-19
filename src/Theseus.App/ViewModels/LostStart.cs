using Theseus.Model.Domain;
using Theseus.Model.Persistence;

namespace Theseus.App.ViewModels;

/// <summary>
/// Says that a start which launched opened no session: in the status bar, on the card and on Waiting for you, in the
/// card's History, and to the session that asked for it, whose call was answered before anyone could know.
/// </summary>
/// <param name="board">The board the card is on.</param>
/// <param name="refusals">What shows a failed start, and tells who asked for it.</param>
/// <param name="events">The cards' History.</param>
/// <param name="warn">The status bar.</param>
/// <param name="isUnregistered">Whether a session launched from here has never been seen to open, by its id.</param>
/// <param name="putBack">Has what the start took to tell its session wait again if it was not read, by the card's key and whether the start is known to have failed.</param>
public sealed class LostStart(BoardViewModel board, StartRefusals refusals, CardEventLog events, Action<string> warn, Func<string, bool> isUnregistered,
    Action<string, bool> putBack)
{
    /// <summary>Says it of one card, and why.</summary>
    /// <param name="key">The card.</param>
    /// <param name="why">Why no session opened.</param>
    /// <param name="isCertain">Whether the start is known to have failed; otherwise it is said only when its session was never seen to open.</param>
    /// <param name="now">The time now.</param>
    public void Say(string key, string why, bool isCertain, DateTimeOffset now)
    {
        putBack(key, isCertain);
        WorkstreamCardViewModel? card = board.Card(key);

        if (!isCertain && (card?.Workstream.LastSessionId is not { } session || !isUnregistered(session)))
        {
            return;
        }

        string reason = why.TrimEnd('.');
        warn($"{card?.Title ?? key} did not start: {reason}.");
        events.Append(new CardEvent(now, key, $"Did not start: {reason}") { Kind = CardEventKind.DidNotStart });

        if (card is null)
        {
            refusals.TellWhoAsked(key, reason);

            return;
        }

        card.Run.IsLaunchInFlight = false;
        refusals.Refused(card.Workstream, reason);
    }
}
