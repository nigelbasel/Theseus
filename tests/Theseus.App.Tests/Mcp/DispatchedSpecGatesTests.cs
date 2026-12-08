using System.Diagnostics;
using Theseus.App.Services;
using Theseus.Model.Mcp;

namespace Theseus.Tests.Mcp;

/// <summary>
/// gates() and accept_spec while the board is busy: each answers within the board's patience, a read saying to ask again
/// and an acceptance kept once the board is free rather than dropped.
/// </summary>
[TestFixture]
public class DispatchedSpecGatesTests
{
    private static readonly BoardPatience Patience = new(TimeSpan.FromMilliseconds(200));

    private BoardThread _board = null!;
    private ManualResetEventSlim _free = null!;
    private RecordingGates _inner = null!;

    [SetUp]
    public void SetUp()
    {
        _board = new BoardThread();
        _free = new ManualResetEventSlim(false);
        _inner = new RecordingGates();
    }

    [TearDown]
    public void TearDown()
    {
        _free.Set();
        _board.Dispose();
        _free.Dispose();
    }

    [Test]
    public void GatesWhileTheBoardIsBusy_AnswersWithinItsPatience_SayingToAskAgain()
    {
        _board.BusyUntil(_free);
        Stopwatch waited = Stopwatch.StartNew();

        string answer = new DispatchedSpecGates(_inner, _board.Dispatcher, Patience).Gates("card");

        Assert.That(waited.Elapsed, Is.LessThan(TimeSpan.FromSeconds(2)));
        Assert.That(answer, Does.Contain("ask again shortly"));
    }

    [Test]
    public void AnAcceptanceWhileTheBoardIsBusy_AnswersWithinItsPatience_AndIsKeptOnceTheBoardIsFree()
    {
        _board.BusyUntil(_free);

        string? answer = new DispatchedSpecGates(_inner, _board.Dispatcher, Patience).ReportAcceptance("card", "slug", "v2", "Accepted.");

        Assert.That(answer, Does.Contain("under way").And.Contain("gates()"));
        Assert.That(_inner.Accepted, Is.Zero);

        _free.Set();

        Assert.That(() => _inner.Accepted, Is.EqualTo(1).After(5000, 20));
    }

    private sealed class RecordingGates : ISpecGates
    {
        private int _accepted;

        public int Accepted => Volatile.Read(ref _accepted);

        public string Gates(string callerKey) => "gates";

        public string? ReportAcceptance(string callerKey, string slug, string version, string ownerWords)
        {
            Interlocked.Increment(ref _accepted);

            return null;
        }
    }
}
