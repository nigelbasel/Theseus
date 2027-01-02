using Theseus.Model.Diagnostics;
using Theseus.Model.Persistence;

namespace Theseus.Tests.Persistence;

[TestFixture]
public class AtomicFileLoggingTests
{
    private static readonly TimeSpan LongerThanALongWait = TimeSpan.FromMilliseconds(400);
    // A save that gave up while the test still held its file would fail the test before it reached the log.
    private static readonly TimeSpan OutlastsTheHold = TimeSpan.FromMinutes(1);
    private string _directory = string.Empty;
    private string _path = string.Empty;

    [SetUp]
    public void SetUp()
    {
        _directory = Path.Combine(Path.GetTempPath(), $"theseus-atomic-log-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_directory);
        _path = Path.Combine(_directory, "store.json");
        AtomicFile.WriteAllText(_path, "first");
        TheseusLog.Start(Path.Combine(_directory, "logs"));
    }

    [TearDown]
    public void TearDown()
    {
        TheseusLog.Stop();
        Directory.Delete(_directory, recursive: true);
    }

    [TestCase(false, "in the background")]
    [TestCase(true, "on the window's thread")]
    public void ASaveThatWaits_IsLoggedWithItsFileAndThread(bool onTheWindow, string thread)
    {
        using FileStream held = new(_path, FileMode.Open, FileAccess.Read, FileShare.Read);
        SaveOnItsOwnThread saving = SaveOnItsOwnThread.Start(() => AtomicFile.WriteAllText(_path, "second", givesUpAfter: OutlastsTheHold),
            onTheWindow ? new SynchronizationContext() : null);

        saving.WaitUntilBlocked();
        Thread.Sleep(LongerThanALongWait);
        held.Dispose();
        saving.Join();

        string line = Waits().Single();
        Assert.That(line, Does.Contain(_path).And.Contain(thread));
    }

    [Test]
    public void ASaveThatDoesNotWait_IsNotLogged()
    {
        AtomicFile.WriteAllText(_path, "second");

        Assert.That(Waits(), Is.Empty);
    }

    [Test]
    public void ASaveThatGivesUp_IsLoggedToo()
    {
        using FileStream held = new(_path, FileMode.Open, FileAccess.Read, FileShare.Read);

        Assert.That(() => AtomicFile.WriteAllText(_path, "second"), Throws.Exception);
        Assert.That(Waits(), Has.Length.EqualTo(1));
    }

    private string[] Waits()
    {
        TheseusLog.Stop();

        return [.. Directory.GetFiles(Path.Combine(_directory, "logs")).SelectMany(File.ReadAllLines)
            .Where(line => line.Contains("waited", StringComparison.Ordinal))];
    }
}
