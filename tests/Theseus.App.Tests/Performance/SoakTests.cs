namespace Theseus.Tests.Performance;

/// <summary>
/// The factory's full load, reproduced against a Theseus server on its own data folder and port: forty sessions calling
/// tools, a lock queue of twenty taking turns, a board refreshing off the window's thread, headless runs whose children
/// never read their stdin or are slow to start, a ten-card project started through the shell every two minutes, and,
/// when THESEUS_SOAK_LOAD is <c>reference</c>, the machine topped up to the recorded working day. It fails on any window
/// operation over 100 ms, a tool call over 2 s, a lock call or grant over 5 s, a project start that did not open every card, or a board still held when it ends.
/// THESEUS_SOAK_REPORT names a file for the report.
/// </summary>
[TestFixture]
[Explicit("A soak run: minutes long, and it loads the machine when asked to")]
[NonParallelizable]
public class SoakTests
{
    private static readonly TimeSpan WarmUp = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan ProjectStartEvery = TimeSpan.FromMinutes(2);

    [Test]
    public async Task TheFactorysLoad_IsHeldWithinTheWindowToolAndLockBudgets()
    {
        SoakProfile profile = SoakProfile.FromEnvironment();
        SoakLatencies latencies = new();
        SoakReport report = new(profile, latencies);
        await using SoakRig rig = SoakRig.Start(profile, latencies);
        using HttpClient client = new() { Timeout = TimeSpan.FromMinutes(5) };
        using LoadGenerator? load = profile.MachineLoad ? new LoadGenerator(profile.MemoryFloorBytes) : null;
        using SoakHeadless headless = new(rig.Window.Dispatcher, rig.Root, latencies, profile.SlowStart);
        using SoakStallWatch stalls = new(latencies);
        DateTime until = DateTime.UtcNow + WarmUp + profile.Duration;
        SoakTraffic traffic = new(client, rig.Port, profile, latencies, until);

        IReadOnlyList<Task> work = [.. traffic.Start(headless), SoakProjectStart.EveryAsync(rig.Window.Dispatcher, latencies, ProjectStartEvery, until)];
        await Task.Delay(WarmUp);
        report.WarmedUp();
        await Task.WhenAll(work);
        TimeSpan stillHeld = rig.Window.Silent;
        latencies.Add("window still held at the end", stillHeld.TotalMilliseconds);
        Publish(report.Text(WarmUp, load?.HeldBytes ?? 0));

        Assert.Multiple(() =>
        {
            Assert.That(Over("window hold", SoakBudgets.Window), Is.Zero, "window operations over 100 ms");
            Assert.That(Over("tool ", SoakBudgets.Tool), Is.Zero, "tool calls over 2 s");
            Assert.That(Over("lock ", SoakBudgets.Lock), Is.Zero, "lock calls over 5 s");
            Assert.That(Over("grant", SoakBudgets.Lock), Is.Zero, "lock grants over 5 s");
            Assert.That(stillHeld, Is.LessThan(TimeSpan.FromSeconds(5)), "the board was still held when the soak ended");
            Assert.That(latencies.Of("project start failed").Count, Is.Zero, "project starts that did not open every card");
        });

        int Over(string measure, TimeSpan budget) => latencies.Of(measure).Count(each => each > budget.TotalMilliseconds);
    }

    private static void Publish(string report)
    {
        TestContext.Out.WriteLine(report);

        if (Environment.GetEnvironmentVariable("THESEUS_SOAK_REPORT") is { Length: > 0 } output)
        {
            File.WriteAllText(output, report);
        }
    }
}
