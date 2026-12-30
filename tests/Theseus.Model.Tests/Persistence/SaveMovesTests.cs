using Theseus.Model.Persistence;

namespace Theseus.Tests.Persistence;

/// <summary>
/// A save in this process waits for a read of the same file in this process, rather than being refused by Windows, which
/// will not move a new version over a file that is open, even to a reader that shares it.
/// </summary>
[TestFixture]
public sealed class SaveMovesTests
{
    private static readonly TimeSpan LongerThanASaveRetries = TimeSpan.FromSeconds(3);
    private string _directory = string.Empty;
    private string _path = string.Empty;

    [SetUp]
    public void SetUp()
    {
        _directory = Path.Combine(Path.GetTempPath(), $"theseus-save-moves-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_directory);
        _path = Path.Combine(_directory, "store.json");
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_directory, recursive: true);

    [Test]
    public void ASave_WhileThisProcessReadsTheFile_WaitsForTheRead_AndSucceeds()
    {
        AtomicFile.WriteAllText(_path, "old");
        using ManualResetEventSlim open = new();
        Task<string> reading = Task.Run(() => SaveMoves.InThisProcess.Read(_path, () =>
        {
            using FileStream stream = new(_path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            open.Set();
            Thread.Sleep(LongerThanASaveRetries);
            using StreamReader reader = new(stream);

            return reader.ReadToEnd();
        }));
        open.Wait();

        Exception? failed = null;
        try
        {
            AtomicFile.WriteAllText(_path, "new");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            failed = exception;
        }

        Assert.Multiple(() =>
        {
            Assert.That(failed, Is.Null, "the save waited for the read rather than being refused");
            Assert.That(reading.Result, Is.EqualTo("old"));
            Assert.That((File.ReadAllText(_path), File.ReadAllText(_path + ".bak")), Is.EqualTo(("new", "old")));
        });
    }
}
