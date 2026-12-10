using System.Diagnostics;
using Theseus.Infrastructure.Platform.Edge;

namespace Theseus.Tests.Platform.Edge;

[TestFixture]
public class HeadlessEdgeTests
{
    private static readonly string CommandPrompt = Environment.GetEnvironmentVariable("ComSpec")!;

    [Test]
    public async Task OnceItsWorkIsFinished_AnEdgeThatDoesNotExitIsEnded_AndItsOutputReturned()
    {
        Stopwatch taken = Stopwatch.StartNew();

        string output = await Edge(TimeSpan.FromSeconds(40)).RunAsync(CommandPrompt, ["/c", "echo finished& ping -n 60 127.0.0.1 >nul"],
            (_, line) => line == "finished", CancellationToken.None);

        Assert.That(output.Trim(), Is.EqualTo("finished"));
        Assert.That(taken.Elapsed, Is.LessThan(TimeSpan.FromSeconds(30)));
    }

    [Test]
    public async Task ItsErrorOutputCanSayItsWorkIsFinished()
    {
        Stopwatch taken = Stopwatch.StartNew();

        await Edge(TimeSpan.FromSeconds(40)).RunAsync(CommandPrompt, ["/c", "echo finished>&2& ping -n 60 127.0.0.1 >nul"],
            (stream, line) => stream == EdgeStream.Errors && line == "finished", CancellationToken.None);

        Assert.That(taken.Elapsed, Is.LessThan(TimeSpan.FromSeconds(30)));
    }

    [Test]
    public async Task AnEdgeThatExits_NeverSayingItsWorkIsFinished_GivesWhatItWrote()
    {
        string output = await Edge(TimeSpan.FromSeconds(40)).RunAsync(CommandPrompt, ["/c", "echo something else"], (_, _) => false, CancellationToken.None);

        Assert.That(output.Trim(), Is.EqualTo("something else"));
    }

    [Test]
    public void UnfinishedWork_IsWaitedForUntilTheTimeout_AndThenRefused()
    {
        TimeoutException refused = Assert.ThrowsAsync<TimeoutException>(() => Edge(TimeSpan.FromSeconds(3))
            .RunAsync(CommandPrompt, ["/c", "echo half& ping -n 60 127.0.0.1 >nul"], (_, line) => line == "finished", CancellationToken.None))!;

        Assert.That(refused.Message, Is.EqualTo("Edge took longer than 3 seconds to test."));
    }

    private static HeadlessEdge Edge(TimeSpan timeout) => new(Path.GetTempPath(), timeout, "to test", reason => new TimeoutException(reason));
}
