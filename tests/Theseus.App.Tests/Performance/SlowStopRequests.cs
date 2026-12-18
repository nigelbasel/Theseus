using System.Collections.Concurrent;
using Theseus.Model.Stopping;

namespace Theseus.Tests.Performance;

/// <summary>A stop store whose every read takes <paramref name="takes"/>, as one on a busy disk does, noting the reads made on <paramref name="watched"/>.</summary>
internal sealed class SlowStopRequests(IStopRequestStore inner, TimeSpan takes, int watched) : IStopRequestStore
{
    public ConcurrentQueue<string> ReadOnWatched { get; } = new();

    public bool Write(PendingStopRequest request, DateTimeOffset? sessionStartedUtc = null) => inner.Write(request, sessionStartedUtc);

    public bool Cancel(string sessionId) => inner.Cancel(sessionId);

    public PendingStopRequest? Claim(string sessionId, DateTimeOffset? deliveredUtc = null) => inner.Claim(sessionId, deliveredUtc);

    public PendingStopRequest? Waiting(string sessionId) => Slowly(nameof(Waiting), () => inner.Waiting(sessionId));

    public IReadOnlyList<PendingStopRequest> Pending() => Slowly(nameof(Pending), inner.Pending);

    public IReadOnlyList<PendingStopRequest> Handed() => Slowly(nameof(Handed), inner.Handed);

    public int Sweep(DateTimeOffset now, Func<PendingStopRequest, bool>? finished = null) => inner.Sweep(now, finished);

    public PendingStopRequest? Delivered(string? sessionId) => Slowly(nameof(Delivered), () => inner.Delivered(sessionId));

    public bool Retire(string? sessionId) => inner.Retire(sessionId);

    public void StartedAgain(string workstreamKey, string sessionId, Func<PendingStopRequest, bool> closed, DateTimeOffset nowUtc) =>
        inner.StartedAgain(workstreamKey, sessionId, closed, nowUtc);

    public bool HasExpired(DateTimeOffset now) => Slowly(nameof(HasExpired), () => inner.HasExpired(now));

    private T Slowly<T>(string read, Func<T> reading)
    {
        if (Environment.CurrentManagedThreadId == watched)
        {
            ReadOnWatched.Enqueue(read);
        }

        Thread.Sleep(takes);

        return reading();
    }
}
