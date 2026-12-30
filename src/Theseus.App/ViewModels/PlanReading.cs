using Theseus.Model.Domain;

namespace Theseus.App.ViewModels;

/// <summary>Every plan file that could be read, by key, and how many could not, as read off the window's thread.</summary>
/// <param name="Plans">The plans, by key.</param>
/// <param name="Unreadable">How many plan files could not be read.</param>
public sealed record PlanReading(IReadOnlyDictionary<string, SessionPlan> Plans, int Unreadable)
{
    /// <summary>The reading with what a card's details have just saved to its plan.</summary>
    public PlanReading WithDetails(Workstream card) => Plans.TryGetValue(card.Key, out SessionPlan? plan)
        ? this with
        {
            Plans = new Dictionary<string, SessionPlan>(Plans, StringComparer.OrdinalIgnoreCase)
            {
                [card.Key] = plan with { Title = card.Title, Cwd = card.WorkingDirectory, AddDirs = card.AddDirectories, Prompt = card.Prompt },
            },
        }
        : this;

    /// <summary>The reading without the plan under <paramref name="key"/>, such as one just deleted.</summary>
    public PlanReading Without(string key) => this with
    {
        Plans = Plans.Where(plan => !string.Equals(plan.Key, key, StringComparison.OrdinalIgnoreCase))
            .ToDictionary(StringComparer.OrdinalIgnoreCase),
    };
}
