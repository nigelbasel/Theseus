using System.Diagnostics;
using Theseus.Model.Persistence;
using Theseus.Tests.ViewModels;

namespace Theseus.Tests.Performance;

/// <summary>A board whose run log holds thousands of runs no one ended, as a machine that lost power or an older log leaves it.</summary>
[TestFixture]
[NonParallelizable]
public class OpenRunsAtStartTests
{
    private const int ManyRuns = 20_000;
    private static readonly TimeSpan Allowed = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan RefreshBudget = TimeSpan.FromSeconds(10);

    [Test]
    public void AShellOverThousandsOfRunsLeftOpen_IsStaged()
    {
        using SyntheticDataFolder fixture = SyntheticDataFolder.Create();
        Stopwatch taken = Stopwatch.StartNew();
        using StagedShell staged = new(fixture.Paths);
        taken.Stop();

        Assert.Multiple(() =>
        {
            Assert.That(staged.Shell.Board.ProjectCards, Has.Count.EqualTo(SyntheticDataFolder.ProjectCount));
            Assert.That(new RunLog(Path.Combine(staged.Fixture.Folders.Data, Path.GetFileName(fixture.Paths.Runs))).Read().Where(run => !run.HasEnded), Is.Empty);
            Assert.That(taken.Elapsed, Is.LessThan(Allowed));
        });
    }

    [Test]
    public void TheFirstRefresh_EndsThousandsOfOpenRuns_WithinItsBudget()
    {
        using SyntheticDataFolder fixture = SyntheticDataFolder.Create();
        using ShellFixture shell = new(DateTimeOffset.Now, fixture.Paths);
        string log = Path.Combine(shell.Folders.Data, Path.GetFileName(fixture.Paths.Runs));
        int open = new RunLog(log).Read().Count(run => !run.HasEnded);

        Stopwatch taken = Stopwatch.StartNew();
        new StandInWindow(shell.Dispatcher).Run(shell.Shell.Refresh);
        taken.Stop();
        TestContext.Out.WriteLine($"First refresh over {open} open runs: {taken.ElapsedMilliseconds} ms");

        Assert.Multiple(() =>
        {
            Assert.That(open, Is.GreaterThan(ManyRuns), "the fixture leaves many runs open");
            Assert.That(new RunLog(log).Read().Count(run => !run.HasEnded), Is.Zero, "the first refresh ends them all");
            Assert.That(taken.Elapsed, Is.LessThan(RefreshBudget));
        });
    }
}
