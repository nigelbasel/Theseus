namespace Theseus.Model.Projects;

/// <summary>The spec a reviewer compares a change with: the version the owner accepted, whatever its file says since.</summary>
/// <param name="Version">The accepted version, short; empty when the owner accepted none.</param>
/// <param name="Text">Its text, or null when it was not kept.</param>
public sealed record SpecForReview(string Version, string? Text)
{
    /// <summary>A step whose owner has accepted no spec.</summary>
    public static readonly SpecForReview None = new(string.Empty, null);

    /// <summary>What the review's brief says to compare the change with.</summary>
    /// <param name="file">Where the accepted text is kept for the reviewer.</param>
    public string InstructionWith(string file) => Version.Length == 0
        ? "The owner has accepted no spec for it, so compare the change with its brief."
        : Text is null
            ? $"The owner accepted version {Version} of its spec, and that text is not available: its file has changed since. Say so in your comments, and compare the change with its brief."
            : $"Compare the change with version {Version} of the spec, the one the owner accepted, which is in {file}. Its spec.md may have changed since; the accepted text is what counts.";
}
