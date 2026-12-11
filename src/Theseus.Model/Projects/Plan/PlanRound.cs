namespace Theseus.Model.Projects;

/// <summary>One round of requirements.</summary>
/// <param name="Number">Its number, from 1.</param>
/// <param name="Name">Its name.</param>
/// <param name="Began">The day it began.</param>
/// <param name="Why">Why the requirements changed.</param>
/// <param name="By">Who changed them.</param>
public sealed record PlanRound(int Number, string Name, DateOnly Began, string Why, string By);
