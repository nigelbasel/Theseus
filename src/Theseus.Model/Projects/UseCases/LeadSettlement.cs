namespace Theseus.Model.Projects.UseCases;

/// <summary>What came of a project's lead's choice for a step whose review and tests did not settle.</summary>
/// <param name="Text">What the lead is told.</param>
/// <param name="IsRefused">Whether nothing was changed.</param>
public sealed record LeadSettlement(string Text, bool IsRefused = false);
