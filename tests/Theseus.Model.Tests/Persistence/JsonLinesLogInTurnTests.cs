using Theseus.Model.Persistence;

namespace Theseus.Tests.Persistence;

/// <summary>Appends made later are read at once, written in the order they were made, and each written once.</summary>
[TestFixture]
public class JsonLinesLogInTurnTests
{
    private static readonly TimeSpan TimeLimit = TimeSpan.FromSeconds(20);

    private readonly List<Action> _later = [];
    private string _directory = null!;
    private string _path = null!;
    private JsonLinesLog<int> _log = null!;

    [SetUp]
    public void SetUp()
    {
        _later.Clear();
        _directory = Directory.CreateTempSubdirectory("theseus-log-").FullName;
        _path = Path.Combine(_directory, "events.jsonl");
        _log = new JsonLinesLog<int>(_path);
        _log.Append(1);
        _log.Saves.Later = write =>
        {
            _later.Add(write);

            return true;
        };
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_directory, recursive: true);

    [Test]
    public void AnAppendStillWaiting_IsReadAfterThoseInTheFile()
    {
        bool kept = _log.Append(2, 3);

        Assert.That((kept, InTheFile()), Is.EqualTo((true, "1")));
        Assert.That(_log.Read(), Is.EqualTo(new[] { 1, 2, 3 }));
        Assert.That(_log.Lines(), Is.EqualTo(new[] { "1", "2", "3" }));
    }

    [Test]
    public void AnAppendMadeLater_IsWrittenOnce_HoweverOftenItIsAskedFor()
    {
        _log.Append(2);
        _later[0]();
        _later[0]();
        _log.Flush();

        Assert.That((InTheFile(), _log.Read().Count), Is.EqualTo(("1,2", 2)));
    }

    [Test]
    public void AnAppendWhoseCallerWaits_IsWrittenAfterThoseWaiting()
    {
        _log.Append(2);
        _log.Saves.Later = null;

        _log.Append(3);

        Assert.That(InTheFile(), Is.EqualTo("1,2,3"));
    }

    [Test]
    public void ShorteningALog_KeepsWhatWasWaiting_Once()
    {
        _log.Append(2);

        _log.Shorten(_log.Read());
        _later[0]();

        Assert.That(InTheFile(), Is.EqualTo("1,2"));
    }

    [Test]
    public void AnAppend_DoesNotWaitForOneHeldUp()
    {
        Task held;

        using (new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            _log.Append(2);
            held = Task.Run(_later[0]);
            Thread.Sleep(20);
            _log.Append(3);

            Assert.That(held.IsCompleted, Is.False, "the first is still held up");
        }

        Assert.That(held.Wait(TimeLimit), Is.True);
        _log.Flush();
        Assert.That(InTheFile(), Is.EqualTo("1,2,3"));
    }

    [Test]
    public void AnAppendNobodyCanWrite_IsNotRead_AndTheNextIsWritten()
    {
        _log.Saves.Later = null;
        bool isWritten;

        using (new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            isWritten = _log.Append(2);
        }

        Assert.That((isWritten, _log.Append(3), InTheFile()), Is.EqualTo((false, true, "1,3")));
        Assert.That(_log.Read(), Is.EqualTo(new[] { 1, 3 }));
    }

    [Test]
    public void AReader_NeverMissesOrRepeatsAnAppend_WhileItIsBeingWritten()
    {
        const int Appends = 300;
        using CancellationTokenSource over = new();
        List<int> counts = [];
        Task reading = Task.Run(() =>
        {
            while (!over.IsCancellationRequested)
            {
                IReadOnlyList<int> read = _log.Read();
                counts.Add(read.Distinct().Count() == read.Count && read.SequenceEqual(read.Order()) ? read.Count : -1);
            }
        });

        for (int each = 2; each <= Appends; each++)
        {
            _log.Append(each);
            Task.Run(_later[^1]).Wait(TimeLimit);
        }

        over.Cancel();
        reading.Wait(TimeLimit);

        Assert.That(counts, Is.Ordered.And.None.EqualTo(-1));
        Assert.That(_log.Read(), Has.Count.EqualTo(Appends));
    }

    private string InTheFile() => string.Join(',', File.ReadAllLines(_path));
}
