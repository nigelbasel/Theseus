using Theseus.Model.Locks;

namespace Theseus.Tests.Locks.Runs;

/// <summary>Result files by path, with no disk.</summary>
public sealed class ResultFilesInMemory(IReadOnlyDictionary<string, string> files) : ITestResultFiles
{
    /// <inheritdoc />
    public string? Read(string path) => files.GetValueOrDefault(path);
}
