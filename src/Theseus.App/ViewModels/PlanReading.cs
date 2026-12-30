using Theseus.Model.Domain;

namespace Theseus.App.ViewModels;

/// <summary>Every plan file that could be read, by key, and how many could not, as read off the window's thread.</summary>
/// <param name="Plans">The plans, by key.</param>
/// <param name="Unreadable">How many plan files could not be read.</param>
public sealed record PlanReading(IReadOnlyDictionary<string, SessionPlan> Plans, int Unreadable)
{
    /// <summary>The reading with <paramref name="plan"/> under <paramref name="key"/>, as just written.</summary>
    public PlanReading With(string key, SessionPlan plan) =>
        this with { Plans = new Dictionary<string, SessionPlan>(Plans, StringComparer.OrdinalIgnoreCase) { [key] = plan } };

    /// <summary>The reading without the plan under <paramref name="key"/>, such as one just deleted.</summary>
    public PlanReading Without(string key) => this with
    {
        Plans = Plans.Where(plan => !string.Equals(plan.Key, key, StringComparison.OrdinalIgnoreCase))
            .ToDictionary(StringComparer.OrdinalIgnoreCase),
    };
}
