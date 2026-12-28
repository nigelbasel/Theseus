namespace Theseus.Model.Projects;

/// <summary>What review and tests ask of the board: the step's Review and Tests cards, and its building card.</summary>
public interface ICheckCards
{
    /// <summary>
    /// The step's card of this role, made beneath it if it has none, planned whole with its brief and, as its folder,
    /// the step's worktree for a reviewer and the copy of it for a tester; its key. Throws <see cref="InvalidOperationException"/>, saying why, when it cannot be made.
    /// </summary>
    /// <param name="step">The step.</param>
    /// <param name="role">Reviewer or Tester.</param>
    /// <param name="reach">The folders the card's sessions reach besides the step's own.</param>
    /// <param name="brief">The brief of this pass, the card's prompt.</param>
    string CardFor(CheckStepFacts step, Domain.WorkstreamRole role, IReadOnlyList<string> reach, string brief);

    /// <summary>Whether a card's session is running or starting.</summary>
    bool IsRunning(string key);

    /// <summary>Starts a card afresh with this brief; null once it is starting, else why it could not be started.</summary>
    string? Start(string key, string brief);

    /// <summary>Tells the building card something: queued for its next turn when it runs, else given when it next starts.</summary>
    /// <param name="builder">The building card.</param>
    /// <param name="text">What it is told.</param>
    /// <param name="start">Whether to start it, if it is stopped, so it acts on what it is told.</param>
    /// <returns>Whether it reached a running session, or started one with it.</returns>
    bool Tell(string builder, string text, bool start);

    /// <summary>
    /// Tells the lead of the building card's project something for the whole project: with its next turn, waking it when it is
    /// idle, or when it next starts. It never starts the lead.
    /// </summary>
    /// <returns>False when the project has no lead to tell.</returns>
    bool TellLead(string builder, string text);

    /// <summary>The key of the lead card of the building card's project, or null when it has none.</summary>
    string? LeadOf(string builder);

    /// <summary>Pauses the building card, saying why.</summary>
    void Pause(string builder, string reason);

    /// <summary>Lifts the pause its review and tests put on the building card, and no other, without starting it.</summary>
    void LiftPause(string builder);
}
