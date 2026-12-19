namespace Theseus.Model.Projects;

/// <param name="Number">Its number, from 1.</param>
/// <param name="Why">Why the requirements changed.</param>
public sealed record PlanRound(int Number, string Name, DateOnly Began, string Why, string By);
