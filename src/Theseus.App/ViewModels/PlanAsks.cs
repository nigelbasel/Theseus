namespace Theseus.App.ViewModels;

/// <summary>What the project view asks the owner when it changes the plan.</summary>
/// <param name="Objective">Asks for a new objective; null when cancelled.</param>
/// <param name="Choose">Asks to choose one of a list (title, prompt, items); the place chosen, from 0, or null when cancelled.</param>
public sealed record PlanAsks(Func<NewObjective?> Objective, Func<string, string, IReadOnlyList<string>, int?> Choose)
{
    /// <summary>Asks for the reason of a decision, in a box with room for it; null when cancelled.</summary>
    public Func<ReasonAsked, string?>? Reason { get; init; }
}
