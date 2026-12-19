using Theseus.Model.Domain;
using Theseus.Model.Persistence;

namespace Theseus.App.ViewModels;

/// <summary>
/// Says that a start which launched opened no session: in the status bar, on the card and on Waiting for you, in the
/// card's History, and to the session that asked for it, whose call was answered before anyone could know.
/// </summary>
/// <param name="board">The board the card is on.</param>
/// <param name="refusals">What shows a failed start, and knows who asked for it.</param>
/// <param name="events">The cards' History.</param>
/// <param name="warn">The status bar.</param>
/// <param name="tell">Tells a card's session something, by the card's key.</param>
public sealed class LostStart(BoardViewModel board, StartRefusals refusals, CardEventLog events, Action<string> warn, Action<string, string> tell)
{
    /// <summary>Says it of one card, and why.</summary>
    public void Say(string key, string why, DateTimeOffset now)
    {
        WorkstreamCardViewModel? card = board.Card(key);
        string title = card?.Title ?? key;

        warn($"{title} did not start: {why}.");
        events.Append(new CardEvent(now, key, $"Did not start: {why}") { Kind = CardEventKind.DidNotStart });

        if (card is not null)
        {
            card.Run.IsLaunchInFlight = false;
            refusals.Refused(card.Workstream, why);
        }

        if (refusals.TakeAskedBy(key) is { } askedBy)
        {
            tell(askedBy, $"{title}, which you asked to start, did not start after all: {why}.");
        }
    }
}
