using Theseus.App.Services;
using Theseus.Model.Projects;

namespace Theseus.App.ViewModels;

/// <summary>
/// What the owner does with a step its review and tests paused, since they did not settle. Every choice ends that pause,
/// which is what the wait is shown for, so none leaves the question standing.
/// </summary>
public sealed class StuckChecks
{
    private readonly Func<string, CheckStepFacts?> _stepOf;
    private readonly StepCheckRecordBook _records;
    private readonly Action<string> _liftPause;
    private readonly Action<string> _ask;
    private readonly Func<string, string, string> _deliver;
    private readonly Action<string> _stop;
    private readonly ICheckLog _log;
    private readonly Action<string> _notice;

    /// <summary>Creates the owner's ways out of checks that did not settle.</summary>
    /// <param name="stepOf">A building card's coding step, by key, or null.</param>
    /// <param name="records">Every step's check records.</param>
    /// <param name="liftPause">Ends the pause a building card's checks put on it, and reads the board again.</param>
    /// <param name="ask">Asks for a building card's next pass.</param>
    /// <param name="deliver">Gives a card its next instruction, starting it when it may be; what was done, in a line.</param>
    /// <param name="stop">Stops a card until the owner starts it.</param>
    /// <param name="log">Where what the owner chose is said.</param>
    /// <param name="notice">Says a line to the owner.</param>
    public StuckChecks(Func<string, CheckStepFacts?> stepOf, StepCheckRecordBook records, Action<string> liftPause, Action<string> ask,
        Func<string, string, string> deliver, Action<string> stop, ICheckLog log, Action<string> notice)
    {
        _stepOf = stepOf;
        _records = records;
        _liftPause = liftPause;
        _ask = ask;
        _deliver = deliver;
        _stop = stop;
        _log = log;
        _notice = notice;
    }

    /// <summary>Another pass starts now, on the work as it is committed.</summary>
    public void RunAgain(string builder) => OnStep(builder, step =>
    {
        _records.Of(step.RecordsFolder).LetRunOn();
        _liftPause(builder);
        _log.Did(builder, "the owner runs review and tests again");
        _ask(builder);
        _notice($"Review and tests of {step.Title} run again.");
    });

    /// <summary>Its checks close for the owner's reason, and it is told to finish.</summary>
    public void Accept(string builder, string reason) => OnStep(builder, step =>
    {
        _records.Of(step.RecordsFolder).Close($"the owner accepted it as it stands: {reason.Trim().TrimEnd('.')}");
        _liftPause(builder);
        _log.Did(builder, $"the owner accepted it as it stands: {reason.Trim()}");
        _notice(_deliver(builder,
            $"The owner accepted your step as it stands, with its review and tests not settled: {reason.Trim()}{Environment.NewLine}"
            + "Finish it as your brief says: merge, then write your report and call report_back. Ask for review again only if you change it."));
    });

    /// <summary>It goes back to work on the owner's note.</summary>
    public void SendBack(string builder, string note) => OnStep(builder, step =>
    {
        _records.Of(step.RecordsFolder).LetRunOn();
        _liftPause(builder);
        _log.Did(builder, "the owner sent it back with a note");
        _notice(_deliver(builder,
            $"The owner sent your step back, since its review and tests did not settle: {note.Trim()}{Environment.NewLine}"
            + "Commit what you change, then call now_at(\"review\", ...) for another pass."));
    });

    /// <summary>It stays stopped until the owner starts it.</summary>
    public void Stop(string builder)
    {
        _stop(builder);
        _liftPause(builder);
        _log.Did(builder, "the owner stopped it, since its review and tests did not settle");
    }

    private void OnStep(string builder, Action<CheckStepFacts> act)
    {
        if (_stepOf(builder) is { } step)
        {
            act(step);
        }
        else
        {
            _notice($"{builder} is in no project that can be read just now, so nothing was changed.");
        }
    }
}
