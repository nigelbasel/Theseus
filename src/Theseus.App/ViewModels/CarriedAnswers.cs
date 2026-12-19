using Theseus.Model.Projects;
using Theseus.Model.Questions;
using Theseus.Model.Running;

namespace Theseus.App.ViewModels;

/// <summary>
/// What the owner said on the board that a start took with it, such as an answer to a question: it waits again for the
/// card's next start when this one fails before its session can have read it.
/// </summary>
/// <param name="tells">Where it waits.</param>
/// <param name="questions">The questions, whose wait clears when a start takes the answer.</param>
/// <param name="sessionOf">The session a card last opened, by the card's key.</param>
/// <param name="unregistered">The sessions launched from here that have never been seen to open, with when they were launched.</param>
/// <param name="clock">The time now.</param>
public sealed class CarriedAnswers(SessionTells tells, IOwnerQuestionBook questions, Func<string, string?> sessionOf, Dictionary<string, DateTimeOffset> unregistered,
    Func<DateTimeOffset> clock)
{
    private readonly Dictionary<string, (CardStart Start, DateTimeOffset At)> _carried = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>A start was refused before it launched.</summary>
    public void Refused(CardStart start)
    {
        ArgumentNullException.ThrowIfNull(start);
        WaitAgain(start);
    }

    /// <summary>A start launched, in this session; what came for the last one meanwhile waits for it.</summary>
    public void Launched(CardStart start, string session)
    {
        ArgumentNullException.ThrowIfNull(start);
        Forget(start.Workstream.Key);
        tells.Follow(start.PreviousSession, session, clock());

        if (start.TookTell is not null)
        {
            _carried[start.Workstream.Key] = (start, clock());
            questions.ClearAnswered(start.PreviousSession);
        }
    }

    /// <summary>A card started by another way than a <see cref="CardStart"/>: its last start is over, and what that took was read.</summary>
    public void Forget(string key) => _carried.Remove(key);

    /// <summary>A session that died as it resumed was opened again under another id, which takes what waits for it.</summary>
    public void Replaced(string previous, string next)
    {
        if (unregistered.Remove(previous, out DateTimeOffset launched))
        {
            unregistered[next] = launched;
        }

        tells.Follow(previous, next, clock());
    }

    /// <summary>A card's session ended, or never opened.</summary>
    /// <param name="key">The card.</param>
    /// <param name="isCertain">Whether its start is known to have failed.</param>
    public void Lost(string key, bool isCertain)
    {
        // A session that ends as it opens may have read it: told twice is better than never.
        if (_carried.Remove(key, out (CardStart Start, DateTimeOffset At) carried)
            && (isCertain || clock() - carried.At <= RunRecord.StartLimit || (sessionOf(key) is { } session && unregistered.ContainsKey(session))))
        {
            WaitAgain(carried.Start);
        }
    }

    private void WaitAgain(CardStart start)
    {
        if (start.TookTell is { } tell)
        {
            tells.Queue(start.Workstream.Key, start.Workstream.Title, sessionOf(start.Workstream.Key) ?? start.PreviousSession, tell, clock());
        }
    }
}
