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
/// <param name="isUnregistered">Whether a session launched from here has never been seen to open, by its id.</param>
/// <param name="clock">The time now.</param>
public sealed class CarriedAnswers(SessionTells tells, IOwnerQuestionBook questions, Func<string, bool> isUnregistered, Func<DateTimeOffset> clock)
{
    private readonly Dictionary<string, (CardStart Start, string Session, DateTimeOffset At)> _carried = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>A start was refused before it launched.</summary>
    public void Refused(CardStart start)
    {
        ArgumentNullException.ThrowIfNull(start);
        WaitAgain(start, start.PreviousSession);
    }

    /// <summary>A start launched, in this session.</summary>
    public void Launched(CardStart start, string session)
    {
        ArgumentNullException.ThrowIfNull(start);
        _carried.Remove(start.Workstream.Key);

        if (start.TookTell is not null)
        {
            _carried[start.Workstream.Key] = (start, session, clock());
            questions.ClearAnswered(start.PreviousSession);
        }
    }

    /// <summary>A card's start came to nothing after it launched.</summary>
    public void Lost(string key)
    {
        // A session that ends as it opens may have read it: told twice is better than never.
        if (_carried.Remove(key, out (CardStart Start, string Session, DateTimeOffset At) carried)
            && (isUnregistered(carried.Session) || clock() - carried.At <= RunRecord.StartLimit))
        {
            WaitAgain(carried.Start, carried.Session);
        }
    }

    private void WaitAgain(CardStart start, string? session)
    {
        if (start.TookTell is { } tell)
        {
            tells.Queue(start.Workstream.Key, start.Workstream.Title, session, tell, clock());
        }
    }
}
