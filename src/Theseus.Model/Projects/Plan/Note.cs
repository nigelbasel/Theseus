namespace Theseus.Model.Projects;

/// <summary>A part of the plan that is the owner's prose.</summary>
/// <param name="Heading">Its heading.</param>
/// <param name="Text">What it says, word for word.</param>
public sealed record Note(string Heading, string Text) : PlanSection;
