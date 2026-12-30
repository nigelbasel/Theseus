using System.IO;
using Theseus.Model.Stopping;

namespace Theseus.Tests.Stopping;

/// <summary>A stop store on a disk that takes no more.</summary>
internal sealed class UnwritableStopRequests(IStopRequestStore inner) : IStopRequestStore
{
    public const string Why = "The disk is full.";

    public bool Write(PendingStopRequest request, DateTimeOffset? sessionStartedUtc = null) => throw new IOException(Why);

    public bool Cancel(string sessionId) => inner.Cancel(sessionId);

    public PendingStopRequest? Claim(string sessionId, DateTimeOffset? deliveredUtc = null) => inner.Claim(sessionId, deliveredUtc);

    public PendingStopRequest? Waiting(string sessionId) => inner.Waiting(sessionId);

    public IReadOnlyList<PendingStopRequest> Pending() => inner.Pending();

    public IReadOnlyList<PendingStopRequest> Handed() => inner.Handed();

    public int Sweep(DateTimeOffset now, Func<PendingStopRequest, bool>? finished = null) => inner.Sweep(now, finished);

    public PendingStopRequest? Delivered(string? sessionId) => inner.Delivered(sessionId);

    public bool Retire(string? sessionId) => inner.Retire(sessionId);

    public void StartedAgain(string workstreamKey, string sessionId, Func<PendingStopRequest, bool> closed, DateTimeOffset nowUtc) =>
        inner.StartedAgain(workstreamKey, sessionId, closed, nowUtc);

    public bool HasExpired(DateTimeOffset now) => inner.HasExpired(now);
}
