namespace Theseus.Model.Projects;

/// <summary>A test that fails on the step's base commit too, so it is a defect of the project and not the step's.</summary>
/// <param name="Test">The test's name.</param>
/// <param name="Error">Its error there.</param>
public sealed record BaseFailure(string Test, string Error)
{
    /// <summary>The failure as a pass shows it.</summary>
    public string Line => $"{Test} fails on the primary too, not this step's: {Error}";
}
