using Theseus.Model.Diagnostics;
using Theseus.Model.Domain;
using Theseus.Model.Links;
using Theseus.Model.Projects;
using Theseus.Model.Sessions;
using Theseus.Model.Stopping;

namespace Theseus.App.ViewModels;

public sealed partial class ShellViewModel
{
    private SessionTells? _sessionTells;

    private SessionTells Tells => _sessionTells ??= new SessionTells(_stores.Tells, _stores.OwnerEvents);

    /// <summary>What the owner said that a start took with it.</summary>
    public CarriedAnswers CarriedAnswers => field ??= new CarriedAnswers(Tells, _stores.CarriedAnswers, Questions, _notYetRegistered,
        _stores.LastWrote, Board.RememberSession, new ResumePoint(_plans), () => _clock.UtcNow);

    /// <summary>The prompts sessions are stopped at, as the hook recorded them (1.6).</summary>
    public Theseus.Model.Questions.PermissionPromptStore Prompts => _stores.Prompts;

    /// <summary>Where reports are read and decided; set by the composition root.</summary>
    public ReportDesk? Reports { get; set; }

    /// <summary>A card's next instruction from the user: told when it runs, started with it when it may be; what was done.</summary>
    public string Deliver(string cardKey, string text) => Board.Card(cardKey) is not { } card ? $"{cardKey} is not on the board, so no session is told."
        : GiveNext(card, text) ? Idle.WakeToRead(card)
        : !card.IsLive && !IsHeld(card) && _projectReads.Members.Of(card.Key) is not null && StartWith(card, text) is null ? $"{card.Title} is started with it."
        : $"{card.Title} is not running; it reads it in events() when it next starts.";

    internal string? StartWith(WorkstreamCardViewModel card, string text, string trigger = "SentBack") => StartForSession([card.Workstream with { StartInstruction = text }], trigger);

    // Work given to a session Theseus is closing keeps it open, and starts its finish again.
    internal bool GiveNext(WorkstreamCardViewModel card, string text)
    {
        if (card.Workstream.LastSessionId is { } session && !IsHeld(card) && _stores.TheseusAskedToStop(card.Key, session))
        {
            _endedByThemselves.RemoveWhere(ended => ended.Session == session);
            _stores.StopRequests.Cancel(session);
            _stores.StopRequests.Retire(session);
        }

        if (!Tell(card, text))
        {
            return false;
        }

        _stores.CardEvents.Append(new CardEvent(_clock.UtcNow, card.Key, "Given its next instruction") { Instruction = text, Kind = CardEventKind.HandedIn });

        return true;
    }

    /// <summary>Logs a line for a card's events() without telling or starting its session.</summary>
    public void LogFor(string key, string text) => Tells.Tell(key, Board.Card(key)?.Title ?? key, false, null, text, _clock.UtcNow);

    /// <summary>Opens the New dialog for a follow-on spawned from a card.</summary>
    public Command SpawnFollowOnCommand { get; }

    /// <summary>
    /// Tells a card's session of something the owner did on the board (1.1e AC 27a): logged for events(), and given to a
    /// running session with its next turn, joined to anything else still waiting for it. Whether a session was running.
    /// It never starts a card.
    /// </summary>
    private bool Tell(WorkstreamCardViewModel? card, string text) =>
        card is not null && Tells.Tell(card.Key, card.Title, card.IsLive, card.Workstream.LastSessionId, text, _clock.UtcNow);

    /// <summary>events() (1.1e AC 27a): what the owner did on the board that concerns the calling card, since it last asked.</summary>
    public string EventsFor(string callerKey) =>
        OwnerEvents.Describe(_stores.OwnerEvents.TakeNew(callerKey, _clock.UtcNow), TimeZoneInfo.Local);

    /// <summary>
    /// A report was confirmed on the board. A verifier's job ends there, so its card is stopped as a Stop press would
    /// stop it; any other finished card is ended by <see cref="EndFinishedCards"/> once it is idle.
    /// </summary>
    public void ReportConfirmed(Link link)
    {
        PieceEvents?.ReportConfirmed(link, Board.Cards.FirstOrDefault(card => string.Equals(card.Workstream.Key, link.From, StringComparison.OrdinalIgnoreCase))?.Workstream);
        Reports?.Confirmed(link);

        // Its recipient is told (1.1e AC 27a); in a project a stopped one is started with it (sessions-run-the-project 16a).
        bool byTheseus = link.SatisfiedBy == LinkBook.AcceptedBetweenSteps;
        string confirmed = OwnerEvents.Confirmed(link.Kind, Board.Card(link.From)?.Title ?? link.From, link.Output, byTheseus);

        // Only a report back starts its parent: accepting a hand-over tells the card it was for (review of PR 2, finding 3).
        if (!Tell(Board.Card(link.To), confirmed) && link.Kind == LinkKind.ReportsBack && Board.Card(link.To) is { } parent
            && ReportConfirmStart.StartsParent(parent.Workstream, parent.IsLive))
        {
            Workstream before = parent.Workstream;

            if (before.IsPaused)
            {
                parent.Workstream = before.Resume();
                Board.Persist(parent);
            }

            if (StartForSession([parent.Workstream with { StartInstruction = confirmed }], "ReportConfirmed", why => ParentStartEnded(before, why,
                    $"Started by {(byTheseus ? "Theseus accepting" : "your confirming")} {Board.Card(link.From)?.Title ?? link.From}'s report")) is { } notStarted)
            {
                Warn(notStarted);
            }
        }

        if (Board.Card(link.From) is not { IsLive: true } card
            || !VerifierEnding.StopsOnConfirm(link.Kind, card.Workstream.Role))
        {
            return;
        }

        TheseusLog.Information("Stopping {Verifier}: its report was confirmed, so its job is done", card.Key);
        BeginStop(CardSteps(card));
    }

    private void ParentStartEnded(Workstream before, string? notStarted, string started)
    {
        if (notStarted is null)
        {
            _stores.CardEvents.Append(new CardEvent(_clock.UtcNow, before.Key, started) { Kind = CardEventKind.Started });
        }
        else if (before.IsPaused && !IsUnderWay(before.Key))
        {
            // A pause the owner set while it was starting stands.
            Board.Change(before.Key, now => now.IsPaused ? now : now.WithHold(before.Hold));
        }
    }

    /// <summary>Tells a card's session by its key, logged for events() even when the card is not on the board just now.</summary>
    private void TellKey(string key, string text)
    {
        if (Board.Card(key) is { } card)
        {
            Tell(card, text);
        }
        else
        {
            Tells.Tell(key, key, false, null, text, _clock.UtcNow);
        }
    }
}
