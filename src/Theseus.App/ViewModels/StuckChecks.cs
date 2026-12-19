using Theseus.App.Services;
using Theseus.Model.Domain;
using Theseus.Model.Projects;

namespace Theseus.App.ViewModels;

/// <summary>
/// What the owner does with a step its review and tests paused, since they did not settle. A choice that is carried out ends
/// that pause, which is what the wait is shown for; one that cannot be leaves the pause, so the question stands.
/// </summary>
public sealed class StuckChecks
{
    private readonly Func<string, WorkstreamCardViewModel?> _cardOf;
    private readonly Func<Workstream, CheckStepFacts?> _stepOf;
    private readonly StepCheckRecordBook _records;
    private readonly Func<string, string?> _holdOnceLifted;
    private readonly Action<WorkstreamCardViewModel, Workstream> _save;
    private readonly Action<string> _ask;
    private readonly Func<bool> _canTell;
    private readonly Func<string, string, string> _tell;
    private readonly Func<WorkstreamCardViewModel, string, string?> _startWith;
    private readonly Action<WorkstreamCardViewModel> _stop;
    private readonly ICheckLog _log;
    private readonly Action<string> _notice;

    /// <summary>Creates the owner's ways out of checks that did not settle.</summary>
    /// <param name="cardOf">A card on the board, by key, or null.</param>
    /// <param name="stepOf">A building card's coding step, or null.</param>
    /// <param name="records">Every step's check records.</param>
    /// <param name="holdOnceLifted">What would still hold a building card once the pause its checks put on it ends, or null.</param>
    /// <param name="save">Saves a card and reads the board again.</param>
    /// <param name="ask">Asks for a building card's next pass.</param>
    /// <param name="canTell">Whether a running card can be given an instruction at all.</param>
    /// <param name="tell">Gives a running card its next instruction, by key, and wakes it to read it; what became of it.</param>
    /// <param name="startWith">Starts a card with an instruction; why it could not, or null.</param>
    /// <param name="stop">Stops a card's running session.</param>
    /// <param name="log">Where what the owner chose is said.</param>
    /// <param name="notice">Says a line to the owner.</param>
    public StuckChecks(Func<string, WorkstreamCardViewModel?> cardOf, Func<Workstream, CheckStepFacts?> stepOf, StepCheckRecordBook records,
        Func<string, string?> holdOnceLifted, Action<WorkstreamCardViewModel, Workstream> save, Action<string> ask,
        Func<bool> canTell, Func<string, string, string> tell, Func<WorkstreamCardViewModel, string, string?> startWith, Action<WorkstreamCardViewModel> stop, ICheckLog log,
        Action<string> notice)
    {
        _cardOf = cardOf;
        _stepOf = stepOf;
        _records = records;
        _holdOnceLifted = holdOnceLifted;
        _save = save;
        _ask = ask;
        _canTell = canTell;
        _tell = tell;
        _startWith = startWith;
        _stop = stop;
        _log = log;
        _notice = notice;
    }

    /// <summary>What keeps a step's review and tests from running again, in words naming the card or its project, or null.</summary>
    public string? HoldOf(string builder) => _holdOnceLifted(builder);

    /// <summary>What keeps a step from being given the owner's words, or null: a closing session would end without reading them.</summary>
    public string? HoldOfWords(string builder) => HoldOf(builder)
        ?? (_cardOf(builder) is not { IsLive: true } card ? null
            : card.Run.IsStopping ? $"{card.Title} is still handing over and closing: try again once it has stopped, or close its tab."
            : !_canTell() ? $"Theseus's stop hook is not installed, so {card.Title} cannot be told from here: close its tab, then try again."
            : null);

    /// <summary>Another pass starts now, on the work as it is committed.</summary>
    public void RunAgain(string builder) => OnStep(builder, HoldOf, (card, records) =>
    {
        records.LetRunOn();
        _save(card, card.Workstream.Resume());
        _log.Did(builder, "the owner runs review and tests again");
        _ask(builder);
        _notice($"Review and tests of {card.Title} are asked to run again.");
    });

    /// <summary>Its checks close for the owner's reason, and it is told to finish.</summary>
    public void Accept(string builder, string reason) => OnStep(builder, HoldOfWords, (card, records) =>
    {
        string? given = Give(card, $"The owner accepted your step as it stands, with its review and tests not settled: {reason.Trim()}{Environment.NewLine}"
                                   + "Finish it as your brief says: merge, then write your report and call report_back. Ask for review again only if you change it.");

        if (given is not null)
        {
            records.Close($"the owner accepted it as it stands: {reason.Trim().TrimEnd('.')}");
            Done(card, $"the owner accepted it as it stands: {reason.Trim()}", $"{card.Title} is accepted as it stands, and is told to finish. {given}");
        }
    });

    /// <summary>It goes back to work on the owner's note.</summary>
    public void SendBack(string builder, string note) => OnStep(builder, HoldOfWords, (card, records) =>
    {
        string? given = Give(card, $"The owner sent your step back, since its review and tests did not settle: {note.Trim()}{Environment.NewLine}"
                                   + "Commit what you change, then call now_at(\"review\", ...) for another pass.");

        if (given is not null)
        {
            records.LetRunOn();
            Done(card, "the owner sent it back with a note", $"{card.Title} is sent back with your note. {given}");
        }
    });

    /// <summary>It stays paused by the owner until he lets it go on, so a session that wants it started asks him.</summary>
    public void Stop(string builder)
    {
        if (_cardOf(builder) is { } card)
        {
            _save(card, card.Workstream.Resume().Pause());

            if (card is { IsLive: true, Run.IsStopping: false })
            {
                _stop(card);
            }

            Done(card, "the owner stopped it, since its review and tests did not settle", $"{card.Title} is stopped until you let it go on.");
        }
        else
        {
            _notice($"{builder} is not on the board just now, so nothing was changed.");
        }
    }

    // How it was given, or null. A paused card cannot be started, so its pause ends first, and is put back when nothing got the text.
    private string? Give(WorkstreamCardViewModel card, string text)
    {
        CardHold? hold = card.Workstream.Hold;
        _save(card, card.Workstream.Resume());

        if (card.IsLive)
        {
            return _tell(card.Key, text);
        }

        if (_startWith(card, text) is not { } why)
        {
            return "It is started with it.";
        }

        _save(card, card.Workstream.WithHold(hold));
        _notice($"{card.Title} could not be given it, so nothing was changed: {why}");

        return null;
    }

    private void Done(WorkstreamCardViewModel card, string logged, string said)
    {
        _log.Did(card.Key, logged);
        _notice(said);
    }

    private void OnStep(string builder, Func<string, string?> holdOf, Action<WorkstreamCardViewModel, StepCheckRecords> act)
    {
        if (_cardOf(builder) is not { } card || _stepOf(card.Workstream) is not { } step)
        {
            _notice($"{builder} is in no project that can be read just now, so nothing was changed.");
        }
        else if (holdOf(builder) is { } hold)
        {
            _notice($"Nothing was changed: {hold}");
        }
        else
        {
            act(card, _records.Of(step.RecordsFolder));
        }
    }
}
