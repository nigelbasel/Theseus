using Theseus.Model.Domain;
using Theseus.Model.Projects;
using Theseus.Model.Questions;
using Theseus.Model.Running;
using Theseus.Model.Sessions;

namespace Theseus.App.ViewModels;

/// <summary>
/// What the owner said on the board that a start took with it, such as an answer to a question: it waits again for the
/// card's next start when this one fails before its session can have read it, also when Theseus restarted in between.
/// It follows the session a start opened, so it also takes the card back to its conversation when the session opened in
/// place of one that died came to nothing too.
/// </summary>
/// <param name="tells">Where it waits.</param>
/// <param name="store">What each start carries.</param>
/// <param name="questions">The questions, whose wait clears when a start takes the answer.</param>
/// <param name="unregistered">The sessions launched from here that have never been seen to open, with when they were launched.</param>
/// <param name="lastWrote">When a session last wrote to its transcript, or null when it has none.</param>
/// <param name="remember">Gives a card on the board, by its key, the session it now has.</param>
/// <param name="plans">Gives its plan file that session.</param>
/// <param name="clock">The time now.</param>
public sealed class CarriedAnswers(SessionTells tells, CarriedAnswerStore store, IOwnerQuestionBook questions,
    Dictionary<string, DateTimeOffset> unregistered, Func<string, DateTimeOffset?> lastWrote, Action<string, string> remember, ResumePoint plans,
    Func<DateTimeOffset> clock)
{
    private readonly Dictionary<string, (string Previous, string Next)> _replaced = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Runs reading and writing off the window's thread, then what it gives back on it. Unset, it runs in place.</summary>
    public Func<Func<Action>, Task>? OffThread { get; set; }

    /// <summary>What waits for a card's session, taken for its start, on any thread; null when nothing does.</summary>
    public string? Take(Workstream workstream)
    {
        ArgumentNullException.ThrowIfNull(workstream);
        SettleInherited(workstream);

        // Kept before it is taken, so there is no moment when Theseus could close and lose it.
        if (workstream.LastSessionId is { } session && tells.Waiting.Waiting(session) is { } waiting && waiting.ExpiresUtc > clock())
        {
            store.Keep(workstream.Key, new CarriedAnswer(workstream.Title, waiting.Text, session, clock()));
        }

        return tells.TakeForStart(workstream.LastSessionId, clock());
    }

    /// <summary>A start was refused before it launched.</summary>
    public void Refused(CardStart start)
    {
        ArgumentNullException.ThrowIfNull(start);

        if (start.TookTell is not null)
        {
            WaitAgain(start.Workstream.Key);
        }
    }

    /// <summary>A card's headless run was taken out of the queue, or cancelled, before its process began.</summary>
    public void NeverBegan(string key) => WaitAgain(key);

    /// <summary>A card's headless run ended, having started.</summary>
    public void Ended(RunRecord run)
    {
        ArgumentNullException.ThrowIfNull(run);

        // A run left from before Theseus restarted can be heard of after the card's next start.
        if (store.Of(run.Workstream) is not { } carried || carried.AtUtc > run.EndedUtc)
        {
            return;
        }

        if (run.HasReadItsPrompt)
        {
            store.Forget(run.Workstream);
        }
        else
        {
            WaitAgain(run.Workstream);
        }
    }

    /// <summary>A start launched, in this session; what came for the last one meanwhile waits for it.</summary>
    public void Launched(CardStart start, string session)
    {
        ArgumentNullException.ThrowIfNull(start);
        bool isTheCards = Began(start.Workstream with { LastSessionId = start.PreviousSession }, session);

        // A resume is the card's session already, and one that died at once may have been replaced by now.
        if (session != start.PreviousSession)
        {
            remember(start.Workstream.Key, session);
        }

        // Once the card has its new session, so an answer given while it was opening is moved too, and a later one waits there itself.
        if (isTheCards && start.PreviousSession is { } previous && previous != session)
        {
            _ = Follow(start.Workstream.Key, previous, session);
        }

        if (start.TookTell is { } told)
        {
            string opened = _replaced.TryGetValue(start.Workstream.Key, out (string Previous, string Next) replaced) ? replaced.Next : session;
            store.Keep(start.Workstream.Key, new CarriedAnswer(start.Workstream.Title, told, opened, clock()));
            questions.ClearAnswered(start.PreviousSession);
        }
    }

    /// <summary>A card, as it was before, was started in this session by another way than a <see cref="CardStart"/>: what its last start took was read.</summary>
    public void StartedOtherwise(Workstream before, string session)
    {
        ArgumentNullException.ThrowIfNull(before);

        if (Began(before, session))
        {
            tells.Follow(before.LastSessionId, session, clock());
        }
    }

    private Task Follow(string key, string previous, string session)
    {
        Func<Action> read = () =>
        {
            tells.Follow(previous, session, clock());

            // The session may have been replaced meanwhile, by a move that found nothing to take with it yet.
            return () =>
            {
                if (_replaced.TryGetValue(key, out (string Previous, string Next) replaced) && replaced.Previous == session)
                {
                    tells.Follow(session, replaced.Next, clock());
                }
            };
        };

        if (OffThread is { } off)
        {
            return off(read);
        }

        read()();

        return Task.CompletedTask;
    }

    // Whether the session is still the card's: it may have died and been replaced before the start itself is heard of.
    private bool Began(Workstream before, string session)
    {
        SettleInherited(before);
        store.Forget(before.Key);

        if (_replaced.TryGetValue(before.Key, out (string Previous, string Next) replaced) && replaced.Previous == session)
        {
            return false;
        }

        _replaced.Remove(before.Key);
        unregistered[session] = clock();

        return true;
    }

    /// <summary>A card's session that died as it resumed was opened again under another id, which takes what waits for it.</summary>
    public void Replaced(string key, string previous, string next)
    {
        _replaced[key] = (previous, next);
        Move(key, previous, next);
    }

    /// <summary>A card's session ended, or never opened.</summary>
    /// <param name="key">The card.</param>
    /// <param name="isCertain">Whether its start is known to have failed.</param>
    public void Lost(string key, bool isCertain)
    {
        if (_replaced.Remove(key, out (string Previous, string Next) replaced) && plans.Session(key) == replaced.Next && lastWrote(replaced.Next) is null)
        {
            Move(key, replaced.Next, replaced.Previous);
            remember(key, replaced.Previous);
            plans.Remember(key, replaced.Previous);
        }

        if (store.Of(key) is not { } carried)
        {
            return;
        }

        // A session that ends as it opens may have read it: told twice is better than never.
        if (isCertain || IsRecent(carried) || unregistered.ContainsKey(carried.Session))
        {
            WaitAgain(key);
        }
        else
        {
            store.Forget(key);
        }
    }

    /// <summary>
    /// Told of each card at every refresh. What a start carried is read once its session has run longer than a start that
    /// fails, and what one carried before Theseus restarted is settled once its session is not there.
    /// </summary>
    /// <param name="workstream">The card.</param>
    /// <param name="liveSince">When its session that is running began, or null when none is.</param>
    public void Recheck(Workstream workstream, DateTimeOffset? liveSince)
    {
        ArgumentNullException.ThrowIfNull(workstream);

        // A run can wait in the queue, and a tab at a question, for longer than a start that fails.
        if (liveSince is { } began)
        {
            store.Opened(workstream.Key, began);
        }

        if (store.Of(workstream.Key) is not { } carried || IsRecent(carried))
        {
            return;
        }

        if (liveSince is not null)
        {
            store.Forget(workstream.Key);
        }
        else
        {
            SettleInherited(workstream);
        }
    }

    private bool IsRecent(CarriedAnswer carried) => clock() - carried.AtUtc <= RunRecord.StartLimit;

    // Nothing heard how a start made before Theseus restarted ended, so its session's own transcript says whether it ran on.
    private void SettleInherited(Workstream workstream)
    {
        if (!store.IsInherited(workstream.Key) || store.Of(workstream.Key) is not { } carried)
        {
            return;
        }

        string session = workstream.LastSessionId ?? carried.Session;

        if (lastWrote(session) is { } wrote && wrote - carried.AtUtc > RunRecord.StartLimit)
        {
            store.Forget(workstream.Key);
        }
        else
        {
            store.Keep(workstream.Key, carried with { Session = session });
            WaitAgain(workstream.Key);
        }
    }

    private void Move(string key, string from, string to)
    {
        unregistered.Remove(from);
        unregistered[to] = clock();
        tells.Follow(from, to, clock());

        if (store.Of(key) is { } carried)
        {
            store.Keep(key, carried with { Session = to });
        }
    }

    private void WaitAgain(string key)
    {
        if (store.Of(key) is { } carried && tells.Queue(key, carried.CardTitle, carried.Session, carried.Text, clock()))
        {
            store.Forget(key);
        }
    }
}
