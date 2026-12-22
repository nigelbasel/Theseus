using Theseus.Model.Locks;

namespace Theseus.Infrastructure.Persistence.Locks;

/// <summary>Reads test runners' result files from disk, up to a size no real one reaches.</summary>
public sealed class TestResultFiles : ITestResultFiles
{
    private const long LargestBytes = 200L * 1024 * 1024;

    /// <inheritdoc />
    public string? Read(string path)
    {
        try
        {
            return new FileInfo(path) is { Exists: true, Length: <= LargestBytes } ? File.ReadAllText(path) : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }
}
