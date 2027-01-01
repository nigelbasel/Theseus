using Theseus.Model.Persistence;

namespace Theseus.Tests.Persistence;

/// <summary>Saves of a document in memory: each writes it as it is at its turn, now or when it is let go later.</summary>
[TestFixture]
public class SavesInTurnTests
{
    private readonly List<Action> _later = [];
    private readonly List<int> _written = [];
    private int _document;
    private bool _isWritable;
    private SavesInTurn _saves = null!;

    [SetUp]
    public void SetUp()
    {
        _later.Clear();
        _written.Clear();
        _document = 0;
        _isWritable = true;
        _saves = new SavesInTurn(() =>
        {
            if (_isWritable)
            {
                _written.Add(_document);
            }

            return _isWritable;
        });
    }

    [Test]
    public void ASaveNobodyTakes_IsWrittenBeforeItReturns_AndSaysWhetherItWas()
    {
        bool first = Change(1);
        _isWritable = false;

        Assert.That((first, Change(2), _written), Is.EqualTo((true, false, new List<int> { 1 })));
    }

    [Test]
    public void SavesTakenForLater_WriteOnlyTheLastDocument_Once()
    {
        TakeLater();
        Change(1);
        Change(2);
        _later.ForEach(save => save());

        Assert.That(_written, Is.EqualTo(new[] { 2 }));
    }

    [Test]
    public void ClosingBeforeALaterSave_WritesIt_AndClosingAgainWritesNothing()
    {
        TakeLater();
        Change(1);
        _saves.Flush();
        _saves.Flush();

        Assert.That(_written, Is.EqualTo(new[] { 1 }));
    }

    [Test]
    public void ASaveThatFailed_IsTriedAgainAtTheNext()
    {
        TakeLater();
        Change(1);
        _isWritable = false;
        _later.Single()();
        _isWritable = true;
        _saves.Flush();

        Assert.That(_written, Is.EqualTo(new[] { 1 }));
    }

    private bool Change(int document)
    {
        _document = document;

        return _saves.Save();
    }

    private void TakeLater() => _saves.Later = save =>
    {
        _later.Add(save);

        return true;
    };
}
