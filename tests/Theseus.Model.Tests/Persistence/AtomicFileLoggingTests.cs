using Theseus.Model.Diagnostics;
using Theseus.Model.Persistence;

namespace Theseus.Tests.Persistence;

[TestFixture]
public class AtomicFileLoggingTests
{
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
        FileStream held = new(_path, FileMode.Open, FileAccess.Read, FileShare.Read);
        using Timer letGo = new(_ => held.Dispose(), null, 400, Timeout.Infinite);
        SynchronizationContext? before = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(onTheWindow ? new SynchronizationContext() : null);

        try
        {
            AtomicFile.WriteAllText(_path, "second");
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(before);
            held.Dispose();
        }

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
