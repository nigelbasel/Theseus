using Theseus.Model.Running;

namespace Theseus.Tests.Performance;

/// <summary>A headless run's child that exits once its input is closed, as one does after its interrupt.</summary>
internal sealed class ObedientChild(Action<int> exited) : IHeadlessProcess
{
    /// <inheritdoc />
    public int ProcessId => 2147483643;

    /// <inheritdoc />
    public string? LastError => null;

    /// <inheritdoc />
    public void WriteLine(string line)
    {
    }

    /// <inheritdoc />
    public void Close() => _ = Task.Run(() => exited(0));

    /// <inheritdoc />
    public void End()
    {
    }
}
