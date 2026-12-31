namespace Theseus.Model.Projects;

/// <summary>A criterion nobody works on, which says nothing of what it waits for.</summary>
/// <param name="Objective">Its objective's title.</param>
/// <param name="Text">The criterion.</param>
/// <param name="Cards">The cards whose current piece serves the objective, none of them at work.</param>
public sealed record UnattendedCriterion(string Objective, string Text, IReadOnlyList<string> Cards);
