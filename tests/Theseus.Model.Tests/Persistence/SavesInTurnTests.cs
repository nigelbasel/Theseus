using Theseus.Model.Persistence;

namespace Theseus.Tests.Persistence;

/// <summary>
/// Saves of a document kept in memory: none is lost on closing, one that fails is shown and tried again, and the last
/// change is the one the file ends with.
/// </summary>
[TestFixture]
public class SavesInTurnTests
{
    private static readonly TimeSpan TimeLimit = TimeSpan.FromSeconds(20);

    private readonly List<Action> _later = [];
    private string _directory = null!;
    private string _path = null!;
    private StoreHealth _health = null!;
    private DataFiles _files = null!;
    private List<int> _document = [];
    private SavesInTurn _saves = null!;

    [SetUp]
    public void SetUp()
    {
        _later.Clear();
        _document = [0];
        _directory = Directory.CreateTempSubdirectory("theseus-saves-").FullName;
        _health = new StoreHealth();
        _files = new DataFiles(_directory);
        _path = _files.Claim("links.json");
        JsonDocumentStore<List<int>> store = new(_path, "the links between cards", StoreFailureMode.ReadOnly, _health);
        _saves = new SavesInTurn(() => store.Queue(_document), store);
        _files.Defer(_saves);
        _saves.Save();
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_directory, recursive: true);

    [Test]
    public void ASaveNobodyTakes_IsInTheFileWhenItReturns() => Assert.That((Change(1), Saved()), Is.EqualTo((true, 1)));

    [Test]
    public void Closing_WritesAChangeWhoseSaveHasNotBegun()
    {
        TakeLater();
        Change(1);

        _files.FlushDeferred();

        Assert.That(Saved(), Is.EqualTo(1));
    }

    [Test]
    public void Closing_WaitsForASaveUnderWay()
    {
        TakeLater();
        Change(1);
        Task save;
        Task closing;
        bool isClosedWhileHeld;

        using (Held())
        {
            save = Task.Run(_later.Single());
            closing = Task.Run(_files.FlushDeferred);
            isClosedWhileHeld = closing.Wait(TimeSpan.FromMilliseconds(300));
        }

        Assert.That(Task.WaitAll([save, closing], TimeLimit), Is.True);
        Assert.That((isClosedWhileHeld, Saved()), Is.EqualTo((false, 1)));
    }

    [Test]
    public void ASaveThatFails_IsShown_AndMadeAgainByItself_WithoutAnotherChange()
    {
        TakeLater();
        Change(1);
        string shown;

        using (Held())
        {
            _later.Single()();
            shown = _health.Problems.Single().Detail;
        }

        Assert.That(shown, Does.Contain("could not save the links between cards").And.Contain("Theseus keeps trying to save it"));
        Assert.That(() => Saved(), Is.EqualTo(1).After(8000, 50));
        Assert.That(() => _health.Problems, Is.Empty.After(2000, 50), "and the notice goes once it is saved");
    }

    [Test]
    public void TwoQuickChanges_EndWithTheLater_HoweverTheirSavesRun()
    {
        TakeLater();
        Change(1);
        Change(2);

        foreach (Action save in _later.AsEnumerable().Reverse())
        {
            save();
        }

        Assert.That(Saved(), Is.EqualTo(2));
    }

    [Test]
    public void AChangeMadeWhileTheLastIsBeingWritten_IsWrittenAfterIt()
    {
        TakeLater();
        Change(1);
        Task first;

        using (Held())
        {
            first = Task.Run(_later[0]);
            Thread.Sleep(100);
            Change(2);
        }

        Assert.That(Task.WaitAll([first, Task.Run(_later[1])], TimeLimit), Is.True);
        Assert.That(Saved(), Is.EqualTo(2));
    }

    [Test]
    public void AnOlderDocumentHeldUpOnItsWay_IsNeverQueuedAfterANewer()
    {
        JsonDocumentStore<List<int>> store = new(_path, "the links between cards", StoreFailureMode.ReadOnly);
        List<int> document = [1];
        using ManualResetEventSlim read = new();
        using ManualResetEventSlim later = new();
        SavesInTurn saves = new(() =>
        {
            List<int> asItIs = document;

            if (asItIs is [1])
            {
                read.Set();
                later.Wait(TimeSpan.FromMilliseconds(500));
            }

            return store.Queue(asItIs);
        }, store);

        Task older = Task.Run(saves.Save);
        Assert.That(read.Wait(TimeLimit), Is.True);
        document = [2];
        Task newer = Task.Run(() =>
        {
            saves.Save();
            later.Set();
        });

        Assert.That(Task.WaitAll([older, newer], TimeLimit), Is.True);
        Assert.That(Saved(), Is.EqualTo(2));
    }

    [Test]
    public void ChangesFromManyThreads_EndWithEveryOneOfThem()
    {
        Lock gate = new();

        Parallel.For(1, 30, change =>
        {
            lock (gate)
            {
                _document = [.. _document, change];
            }

            _saves.Save();
        });

        Assert.That(Read(), Is.EquivalentTo(Enumerable.Range(0, 30)));
    }

    private bool Change(int document)
    {
        _document = [document];

        return _saves.Save();
    }

    private void TakeLater() => _saves.Later = save =>
    {
        _later.Add(save);

        return true;
    };

    private FileStream Held() => new(_path, FileMode.Open, FileAccess.Read, FileShare.None);

    private int Saved() => Read().Single();

    private List<int> Read() => new JsonDocumentStore<List<int>>(_path, "the links between cards", StoreFailureMode.ReadOnly).Load() ?? [];
}
