using Theseus.Model.Questions;

namespace Theseus.Model.Projects.UseCases;

/// <summary>
/// The project's lead decides what happens to a step whose review and tests did not settle: another pass, the card sent back
/// with a note, or the owner asked.
/// </summary>
public sealed class LeadSettlesChecks
{
    private readonly ICheckCards _cards;
    private readonly Func<string, StepCheckRecords> _records;

    /// <summary>Creates the use case.</summary>
    /// <param name="cards">The board.</param>
    /// <param name="records">A step's check records, by its folder.</param>
    public LeadSettlesChecks(ICheckCards cards, Func<string, StepCheckRecords> records)
    {
        _cards = cards;
        _records = records;
    }

    /// <summary>Why the lead cannot make this choice for the step, or null when it can.</summary>
    /// <param name="step">The step.</param>
    /// <param name="caller">The card that decides, which must be the lead of the step's project.</param>
    /// <param name="choice">What the lead decides.</param>
    /// <param name="words">The lead's note or reason, needed to send it back or to ask the owner.</param>
    /// <param name="ownersAnswer">The owner's answer, given in the lead's tab, to what the lead asked him about the step; empty when there is none.</param>
    public string? WhyNot(CheckStepFacts step, string caller, LeadChecksChoice choice, string words, string ownersAnswer = "")
    {
        ArgumentNullException.ThrowIfNull(step);

        if (!string.Equals(_cards.LeadOf(step.Builder), caller, StringComparison.OrdinalIgnoreCase))
        {
            return $"Only the lead of the project {step.Title} is in decides about its review and tests.";
        }

        CheckHistory history = _records(step.RecordsFolder).Read();

        if (!history.HasGivenUp)
        {
            return $"The review and tests of {step.Title} have not stopped without settling, so there is nothing to decide.";
        }

        if (history.OwnerAskedBecause is { } asked && (choice == LeadChecksChoice.AskOwner || string.IsNullOrWhiteSpace(ownersAnswer)))
        {
            return $"The owner is already asked to decide about {step.Title} ({asked}): wait for him. If he answered you in your tab, give his answer "
                   + "as owners_answer, with run_again or send_back.";
        }

        if (choice != LeadChecksChoice.RunAgain && string.IsNullOrWhiteSpace(words))
        {
            return choice == LeadChecksChoice.SendBack ? "Give a note saying what the card should do." : "Say why the owner must decide, in a sentence he can read with no context.";
        }

        return choice == LeadChecksChoice.AskOwner ? new PlanNumbers().WhyRefused(words) : null;
    }

    /// <summary>
    /// Carries out the lead's choice, which <see cref="WhyNot"/> allows; what came of it. A note that reaches no session changes
    /// nothing but the note, which waits for its next start: the step is paused again and still waits on the lead.
    /// </summary>
    /// <param name="step">The step.</param>
    /// <param name="choice">What the lead decides.</param>
    /// <param name="words">The lead's note or reason.</param>
    /// <param name="ownersAnswer">The owner's answer, given in the lead's tab, to what the lead asked him; empty when there is none.</param>
    public LeadSettlement Run(CheckStepFacts step, LeadChecksChoice choice, string words, string ownersAnswer = "")
    {
        ArgumentNullException.ThrowIfNull(step);

        StepCheckRecords records = _records(step.RecordsFolder);
        bool answersHim = !string.IsNullOrWhiteSpace(ownersAnswer) && records.Read().OwnerAskedBecause is not null;
        string onHisAnswer = answersHim ? $" Done on the owner's answer, \"{ownersAnswer.Trim()}\", so his question leaves Waits for you on the board." : string.Empty;

        if (choice == LeadChecksChoice.AskOwner)
        {
            records.AskOwner(words);

            return new LeadSettlement($"The owner is asked to decide about {step.Title}, in your words, in Waits for you. It stays paused meanwhile.");
        }

        _cards.LiftPause(step.Builder);

        if (choice == LeadChecksChoice.RunAgain)
        {
            records.LetRunOn();

            return new LeadSettlement($"The pause of {step.Title} ends, and another pass of review and tests starts on the work as it is committed.{onHisAnswer}");
        }

        if (!_cards.Tell(step.Builder, $"The project's lead sent your step back, since its review and tests did not settle: {words.Trim()}{Environment.NewLine}"
                + "Commit what you change, then call now_at(\"review\", ...) for another pass.", start: true))
        {
            CheckHistory history = records.Read();
            _cards.Pause(step.Builder, $"Review and tests did not settle after {history.Passes.Count} passes: {history.Sticking}");

            if (answersHim)
            {
                records.OwnerAnswered();
            }

            return new LeadSettlement($"Your note could not be given to {step.Title} now, as no running session took it and it could not be started: "
                                      + "its card says why. It stays paused and still waits on you, and the note is read when it next starts. "
                                      + $"Try again once it can start, or ask the owner.{onHisAnswer}", IsRefused: true);
        }

        records.LetRunOn();

        return new LeadSettlement($"{step.Title} is sent back with your note, and its pause ends.{onHisAnswer}");
    }
}
