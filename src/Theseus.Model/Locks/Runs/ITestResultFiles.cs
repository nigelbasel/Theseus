namespace Theseus.Model.Locks;

/// <summary>The result files test runners write.</summary>
public interface ITestResultFiles
{
    /// <summary>A file's text, or null when it cannot be read.</summary>
    string? Read(string path);
}
