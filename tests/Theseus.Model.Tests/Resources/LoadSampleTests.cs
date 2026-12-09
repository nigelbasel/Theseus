using Theseus.Model.Resources;

namespace Theseus.Tests.Resources;

/// <summary>What one line of the load log says, and how processes are put into kinds for it.</summary>
[TestFixture]
public class LoadSampleTests
{
    private const long Gigabyte = 1024L * 1024 * 1024;

    [Test]
    public void ALine_GivesProcessorMemoryDiskAndEachKind()
    {
        LoadSample sample = new LoadSample(85, new MemoryStatus(17 * Gigabyte, 64 * Gigabyte, 83 * Gigabyte, 140 * Gigabyte),
            new DiskLoad(66, 2), [new ProcessGroupLoad("builds and tests", 92, 40, 9 * Gigabyte, 10)]);

        Assert.That(sample.Line(), Is.EqualTo(
            "processor 85%, available 17.0 of 64.0 GB, committed 83.0 of 140.0 GB, disk 66% queue 2; builds and tests 92 at 40% 9.0 GB"));
    }

    [Test]
    public void ALineWithoutMemoryOrDisk_SaysWhatItHas()
    {
        Assert.That(new LoadSample(12, null, null, []).Line(), Is.EqualTo("processor 12%"));
    }

    [Test]
    public void Processes_AreCountedByKind_AndOthersAreLeftOut()
    {
        ProcessCounters Process(int id, string name, long gigabytes) => new(id, 0, name, 0, 0, gigabytes * Gigabyte, 0);

        IReadOnlyList<ProcessGroupLoad> groups = new ProcessGroups().Of(
        [
            (Process(1, "dotnet", 2), 10, 1),
            (Process(2, "testhost.x86", 1), 5, 1),
            (Process(3, "claude", 1), 30, 0),
            (Process(4, "vmmemWSL", 6), 8, 0),
            (Process(5, "explorer", 1), 50, 0),
        ]);

        Assert.That(groups.Select(group => (group.Name, group.Count, group.CpuPercent)), Is.EqualTo(new[]
        {
            ("Claude sessions", 1, 30.0),
            ("builds and tests", 2, 15.0),
            ("WSL and Docker", 1, 8.0),
        }));
    }
}
