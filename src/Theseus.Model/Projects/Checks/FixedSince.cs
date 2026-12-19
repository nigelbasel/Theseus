namespace Theseus.Model.Projects;

/// <summary>Something a pass found in the commit it checked that the primary, as it now stands, no longer has; so nobody is told to fix it.</summary>
/// <param name="What">What was found: a finding, or a test's full name.</param>
/// <param name="Commit">The commit that fixed it.</param>
public sealed record FixedSince(string What, string Commit)
{
    /// <summary>It as a pass shows it.</summary>
    public string Line => $"Fixed since on the primary, by {Commit}: {What}";
}
