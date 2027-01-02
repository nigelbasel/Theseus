using System.Diagnostics;
using Theseus.Model.Persistence;

namespace Theseus.Tests.Persistence;

[TestFixture]
public class AtomicFileGivesUpTests
{
    private static readonly TimeSpan TwoSeconds = TimeSpan.FromSeconds(2);
    // A loaded machine can keep the save's thread waiting past its limit, but not for this long.
    private static readonly TimeSpan NoLaterThan = TimeSpan.FromSeconds(10);
    private string _directory = string.Empty;
    private string _path = string.Empty;

    [SetUp]
    public void SetUp()
    {
        _directory = Path.Combine(Path.GetTempPath(), $"theseus-atomic-gives-up-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_directory);
        _path = Path.Combine(_directory, "store.json");
        AtomicFile.WriteAllText(_path, "kept");
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_directory, recursive: true);

    [Test]
    public void ASaveGivenNoLimit_GivesUpOnAFileHeldElsewhere_AfterTwoSeconds()
    {
        using FileStream held = new(_path, FileMode.Open, FileAccess.Read, FileShare.Read);
        Stopwatch saving = Stopwatch.StartNew();

        Assert.That(() => AtomicFile.WriteAllText(_path, "lost"), Throws.InstanceOf<IOException>().Or.InstanceOf<UnauthorizedAccessException>());
        saving.Stop();

        Assert.That(saving.Elapsed, Is.GreaterThanOrEqualTo(TwoSeconds).And.LessThan(NoLaterThan));
    }
}
