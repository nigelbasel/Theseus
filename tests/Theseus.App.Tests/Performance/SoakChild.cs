using Theseus.Model.Running;

namespace Theseus.Tests.Performance;

/// <summary>
/// A headless run's child as the soak plays it: one that never reads its stdin, so a write to it blocks until the soak
/// ends, or one that reads and ends after a while.
/// </summary>
internal sealed class SoakChild(int processId, bool neverReads, ManualResetEventSlim soakOver) : IHeadlessProcess
{
    /// <inheritdoc />
    public int ProcessId { get; } = processId;

    /// <inheritdoc />
    public string? LastError => null;

    /// <inheritdoc />
    public void WriteLine(string line)
    {
        if (neverReads)
        {
            soakOver.Wait();
        }
    }

    /// <inheritdoc />
    public void Close()
    {
    }

    /// <inheritdoc />
    public void End()
    {
    }
}
