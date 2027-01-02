using Theseus.Model.Persistence;

namespace Theseus.Tests.Persistence;

[TestFixture]
public class JsonDocumentStoreWriteStartTests
{
    private string _directory = string.Empty;
    private string _path = string.Empty;

    [SetUp]
    public void SetUp()
    {
        _directory = Path.Combine(Path.GetTempPath(), $"theseus-write-start-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_directory);
        _path = Path.Combine(_directory, "document.json");
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_directory, recursive: true);

    [Test]
    public void ADeferredSave_StartsItsWriteAfterHalfASecond_EvenWhileFinishingItIsHeldUp()
    {
        JsonDocumentStore<Note> store = Store();
        store.Save(new Note("first", 1));
        store.Flush();
        string startedWith;

        // A reader holding the document stands in for a slow disk: the new version cannot take its place until it lets go.
        using (new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            store.Save(new Note("second", 2));

            Assert.That(TemporaryFileIsWritten, Is.True.After(3000, 50));
            startedWith = File.ReadAllText(_path);
        }

        store.Flush();

        Assert.That(startedWith, Does.Contain("first"), "the write had started but not finished");
        Assert.That(Store().Load(), Is.EqualTo(new Note("second", 2)));
    }

    private bool TemporaryFileIsWritten() => Directory.EnumerateFiles(_directory, "document.json.*.tmp").Any();

    private JsonDocumentStore<Note> Store() =>
        new(_path, "the note", StoreFailureMode.ReadOnly, durability: Durability.Deferred);

    public sealed record Note(string Text, int Count);
}
