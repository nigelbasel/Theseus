using Theseus.App.ViewModels;
using Theseus.Model.Diagnostics;
using Theseus.Model.Resources;

namespace Theseus.Tests.ViewModels;

[TestFixture]
[Apartment(ApartmentState.STA)]
[NonParallelizable]
public class ResourcesPressureTests
{
    private const long Gigabyte = 1024L * 1024 * 1024;

    private string _logs = string.Empty;

    [SetUp]
    public void SetUp()
    {
        _logs = Path.Combine(Path.GetTempPath(), $"theseus-pressure-{Guid.NewGuid():N}");
        TheseusLog.Start(_logs);
    }

    [TearDown]
    public void TearDown()
    {
        TheseusLog.Stop();
        Directory.Delete(_logs, recursive: true);
    }

    [Test]
    public void ThePressureWarning_IsShownWhenPressureBegins_ClearedWhenItEnds_AndLoggedOnceEachWay()
    {
        using ResourcesViewModel resources = new(() => [], _ => null);

        Observe(resources, Strained(), 3);
        string during = resources.PressureText;
        bool underDuring = resources.UnderPressure;
        Observe(resources, Strained(), 2);
        Observe(resources, Clear(), PressureWatch.ToEnd);
        TheseusLog.Stop();
        string[] lines = File.ReadAllLines(Directory.GetFiles(_logs).Single());

        Assert.Multiple(() =>
        {
            Assert.That(during, Does.StartWith("The machine is under pressure: processor 98% busy"));
            Assert.That(underDuring, Is.True);
            Assert.That(resources.PressureText, Is.Empty);
            Assert.That(resources.UnderPressure, Is.False);
            Assert.That(lines.Count(line => line.Contains("[Warning]", StringComparison.Ordinal) && line.Contains("The machine is under pressure", StringComparison.Ordinal)), Is.EqualTo(1));
            Assert.That(lines.Count(line => line.Contains("The machine is no longer under pressure", StringComparison.Ordinal)), Is.EqualTo(1));
        });
    }

    private static void Observe(ResourcesViewModel resources, LoadSample sample, int times)
    {
        for (int each = 0; each < times; each++)
        {
            resources.ShowPressure(sample);
        }
    }

    private static LoadSample Strained() => Sample(98);

    private static LoadSample Clear() => Sample(20);

    private static LoadSample Sample(double cpu) =>
        new(cpu, new MemoryStatus(30 * Gigabyte, 64 * Gigabyte, 84 * Gigabyte, 150 * Gigabyte), new DiskLoad(10, 0),
            [new ProcessGroupLoad("builds and tests", 50, 45, 11 * Gigabyte, 900)]);
}
