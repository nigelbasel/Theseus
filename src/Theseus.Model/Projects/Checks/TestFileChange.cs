namespace Theseus.Model.Projects;

/// <summary>A test file a step changed.</summary>
/// <param name="Path">Where it is, or was when it is gone.</param>
/// <param name="Before">Its text at the commit the step's branch was made from; empty when the step added it.</param>
/// <param name="After">Its text as the step left it; empty when the step deleted it.</param>
public sealed record TestFileChange(string Path, string Before, string After);
