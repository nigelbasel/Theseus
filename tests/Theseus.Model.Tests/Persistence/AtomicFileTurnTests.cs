using Theseus.Model.Diagnostics;
using Theseus.Model.Persistence;

namespace Theseus.Tests.Persistence;

/// <summary>
/// A save that waits its turn behind a read in this process is logged like one that retried, and its wait is not taken
/// out of the time it gives another process to let go of the file.
/// </summary>
[TestFixture]
public sealed class AtomicFileTurnTests
{
    private static readonly TimeSpan LongerThanALongWait = TimeSpan.FromMilliseconds(400);
    private static readonly TimeSpan LongerThanTheRetries = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan HeldElsewhereAfterTheRead = TimeSpan.FromMilliseconds(300);
    private string _directory = string.Empty;
    private string _path = string.Empty;

    [SetUp]
    public void SetUp()
    {
        _directory = Path.Combine(Path.GetTempPath(), $"theseus-atomic-turn-{Guid.NewGuid():N}");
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

    [Test]
    public void ASaveThatWaitsForARead_IsLoggedWithItsFile()
    {
        using ManualResetEventSlim release = new();
        Task reading = ReadUntil(release);
        SaveOnItsOwnThread saving = SaveOnItsOwnThread.Start(() => AtomicFile.WriteAllText(_path, "second"));

        saving.WaitUntilBlocked();
        Thread.Sleep(LongerThanALongWait);
        release.Set();
        saving.Join();
        reading.Wait();

        Assert.That(Waits().Single(), Does.Contain(_path));
    }

    [Test]
    public void ASaveThatWaitedForARead_StillWaitsForAnotherProcessToLetGo()
    {
        FileStream elsewhere = new(_path, FileMode.Open, FileAccess.Read, FileShare.Read);
        using Timer letGo = new(_ => elsewhere.Dispose(), null, LongerThanTheRetries + HeldElsewhereAfterTheRead, Timeout.InfiniteTimeSpan);
        Task reading = ReadFor(LongerThanTheRetries);

        try
        {
            Assert.That(() => AtomicFile.WriteAllText(_path, "second"), Throws.Nothing);
        }
        finally
        {
            reading.Wait();
            elsewhere.Dispose();
        }

        Assert.That(File.ReadAllText(_path), Is.EqualTo("second"));
    }

    private Task ReadFor(TimeSpan holding)
    {
        using ManualResetEventSlim open = new();
        Task reading = Task.Run(() => SaveMoves.Shared.Read(_path, () =>
        {
            open.Set();
            Thread.Sleep(holding);

            return holding;
        }));
        open.Wait();

        return reading;
    }

    private Task ReadUntil(ManualResetEventSlim release)
    {
        using ManualResetEventSlim open = new();
        Task reading = Task.Run(() => SaveMoves.Shared.Read(_path, () =>
        {
            open.Set();

            return release.Wait(TimeSpan.FromSeconds(30));
        }));
        open.Wait();

        return reading;
    }

    private string[] Waits()
    {
        TheseusLog.Stop();

        return [.. Directory.GetFiles(Path.Combine(_directory, "logs")).SelectMany(File.ReadAllLines)
            .Where(line => line.Contains("waited", StringComparison.Ordinal))];
    }
}
