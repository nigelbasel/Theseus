using Theseus.Model.Locks;

namespace Theseus.Tests.Performance;

/// <summary>Every process and session a soak run names is alive, so a hold ends only when its holder finishes.</summary>
internal sealed class SoakLiveness : ILockLiveness
{
    /// <inheritdoc />
    public string? StartOf(int processId) => "start";

    /// <inheritdoc />
    public bool IsSessionAlive(string sessionId) => true;
}
