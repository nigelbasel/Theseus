using Theseus.Model.Persistence;

namespace Theseus.Tests.Persistence;

[TestFixture]
public class JsonDocumentStoreTests
{
    private string _directory = string.Empty;
    private string _path = string.Empty;

    [SetUp]
    public void SetUp()
    {
        _directory = Path.Combine(Path.GetTempPath(), $"theseus-document-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_directory);
        _path = Path.Combine(_directory, "document.json");
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_directory, recursive: true);

    [Test]
    public void Load_IsNull_BeforeTheFileExists()
    {
        Assert.That(Store().Load(), Is.Null);
    }

    [Test]
    public void Save_ThenLoad_RoundTripsTheDocument()
    {
        JsonDocumentStore<Note> store = Store();

        Assert.That(store.Save(new Note("one", 1)), Is.True);

        Assert.That(Store().Load(), Is.EqualTo(new Note("one", 1)));
    }

    [Test]
    public void Load_ReadsTheFileOnce_SoMemoryIsAuthoritative()
    {
        JsonDocumentStore<Note> store = Store();
        store.Save(new Note("mine", 1));
        File.WriteAllText(_path, "{ \"text\": \"someone else's\", \"count\": 2 }");

        Assert.That(store.Load(), Is.EqualTo(new Note("mine", 1)));
    }

    [Test]
    public void Load_GivesEachCallerItsOwnCopy()
    {
        JsonDocumentStore<List<string>> store = new(_path, "the list", StoreFailureMode.ReadOnly);
        store.Save(["a"]);

        store.Load()!.Add("changed by one caller");

        Assert.That(store.Load(), Is.EqualTo(new[] { "a" }));
    }

    [Test]
    public void AnUnreadableFile_LoadsAsNothing_AndIsNotSavedOver()
    {
        File.WriteAllText(_path, "{ cut off");
        JsonDocumentStore<Note> store = Store();

        Assert.That(store.Load(), Is.Null);
        Assert.That(store.IsUnreadable, Is.True);
        Assert.That(store.Save(new Note("over it", 1)), Is.False);
        Assert.That(File.ReadAllText(_path), Is.EqualTo("{ cut off"));
    }

    [Test]
    public void ADeferredSave_ReachesTheFile_WhenFlushed()
    {
        JsonDocumentStore<Note> store = Store(Durability.Deferred);

        store.Save(new Note("later", 1));
        Assert.That(store.Load(), Is.EqualTo(new Note("later", 1)), "what is waiting is what is read");
        store.Flush();

        Assert.That(Store().Load(), Is.EqualTo(new Note("later", 1)));
    }

    [Test]
    public void DeferredSaves_InABurst_AreWrittenOnce_WithTheLast()
    {
        JsonDocumentStore<Note> store = Store(Durability.Deferred);

        store.Save(new Note("first", 1));
        store.Save(new Note("last", 2));
        store.Flush();

        Assert.That(Store().Load(), Is.EqualTo(new Note("last", 2)));
        Assert.That(File.Exists(_path + ".bak"), Is.False, "one write replaces nothing, so leaves no backup");
    }

    [Test]
    public void ADeferredSave_IsWrittenOnItsOwn_AfterHalfASecond()
    {
        JsonDocumentStore<Note> store = Store(Durability.Deferred);

        store.Save(new Note("soon", 1));

        Assert.That(WriteHasStarted, Is.True.After(3000, 50));
        store.Flush();
        Assert.That(Store().Load(), Is.EqualTo(new Note("soon", 1)));
    }

    [Test]
    public void ADeferredSave_IsWritten_WhileChangesKeepComing()
    {
        JsonDocumentStore<Note> store = Store(Durability.Deferred);

        for (int change = 0; change < 20; change++)
        {
            store.Save(new Note("again", change));
            Thread.Sleep(100);
        }

        bool started = WriteHasStarted();
        store.Flush();

        Assert.That(started, Is.True, "a stream of changes must not put the write off");
        Assert.That(Store().Load(), Is.EqualTo(new Note("again", 19)));
    }

    [Test]
    public void ADeferredSave_IsGivenAtOnce_WhileAFlushWaitsOnTheDisk()
    {
        JsonDocumentStore<Note> store = Store(Durability.Deferred);
        store.Save(new Note("first", 1));
        store.Flush();
        store.Save(new Note("held by the disk", 2));
        Task flush;

        using (new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            flush = Task.Run(store.Flush);
            Thread.Sleep(100);
            Task<bool> save = Task.Run(() => store.Save(new Note("last", 3)));

            Assert.That(save.Wait(TimeSpan.FromMilliseconds(500)), Is.True);
            Assert.That(store.Load(), Is.EqualTo(new Note("last", 3)));
        }

        Assert.That(flush.Wait(TimeSpan.FromSeconds(10)), Is.True);
        Assert.That(() => Store().Load(), Is.EqualTo(new Note("last", 3)).After(8000, 50));
    }

    [Test]
    public void ADeferredSave_ThatFails_IsKept_AndWrittenOnceItCanBe()
    {
        Directory.CreateDirectory(_path);
        JsonDocumentStore<Note> store = Store(Durability.Deferred);

        store.Save(new Note("kept", 1));
        store.Flush();
        Directory.Delete(_path);

        Assert.That(store.Load(), Is.EqualTo(new Note("kept", 1)));
        Assert.That(() => File.Exists(_path), Is.True.After(8000, 50));
    }

    [Test]
    public void Load_IsGivenAtOnce_WhileASaveWaitsOnTheDisk()
    {
        JsonDocumentStore<Note> store = Store();
        store.Save(new Note("saved", 1));
        Task<bool> stalled;

        using (new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            stalled = Task.Run(() => store.Save(new Note("held by the disk", 2)));
            Thread.Sleep(100);
            Task<Note?> load = Task.Run(store.Load);

            Assert.That(load.Wait(TimeSpan.FromMilliseconds(500)), Is.True);
            Assert.That(load.Result, Is.EqualTo(new Note("saved", 1)));
        }

        Assert.That(stalled.Wait(TimeSpan.FromSeconds(10)), Is.True);
    }

    [Test]
    public void TwoSaves_FromTwoThreads_LeaveTheLaterOne()
    {
        JsonDocumentStore<Note> store = Store();
        store.Save(new Note("first", 0));
        Task first;

        using (new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            first = Task.Run(() => store.Save(new Note("first", 1)));
            Thread.Sleep(100);
        }

        Assert.That(first.Wait(TimeSpan.FromSeconds(10)), Is.True);
        store.Save(new Note("second", 2));

        Assert.That(Store().Load(), Is.EqualTo(new Note("second", 2)));
        Assert.That(store.Load(), Is.EqualTo(new Note("second", 2)));
    }

    // A save's first step on disk is its temporary file beside the document; how long the disk then takes is not the store's.
    private bool WriteHasStarted() => Directory.EnumerateFiles(_directory, "document.json*").Any();

    private JsonDocumentStore<Note> Store(Durability durability = Durability.Durable) =>
        new(_path, "the note", StoreFailureMode.ReadOnly, durability: durability);

    public sealed record Note(string Text, int Count);
}
