using Theseus.App.ViewModels;
using Theseus.Model.Abstractions;
using Theseus.Model.Domain;
using Theseus.Model.Sessions;
using Theseus.Tests.Windows;

namespace Theseus.Tests.ViewModels;

/// <summary>What a card has done is read in the background, after its details have opened.</summary>
[TestFixture]
public class DetailDrawerHistoryTests
{
    private readonly List<Func<Action>> _reading = [];
    private BoardFixture _fixture = null!;
    private DetailDrawerViewModel _drawer = null!;

    [SetUp]
    public void SetUp()
    {
        _reading.Clear();
        _fixture = new BoardFixture().With("one").With("two");
        _fixture.Board.Refresh();
        _drawer = new DetailDrawerViewModel(_fixture.Plans, new NoRunLog(), new NoWorkflowRuns(), _ => { })
        {
            Desktop = new RecordingDesktop(),
            Board = _fixture.Board,
            EventsOf = key => [new CardEvent(DateTimeOffset.UnixEpoch, key, $"{key} was made")],
            OffThread = (_, read) =>
            {
                _reading.Add(read);

                return Task.CompletedTask;
            },
        };
    }

    [Test]
    public void TheDetails_OpenBeforeTheCardsHistoryIsRead()
    {
        _drawer.Show(_fixture.Card("one")!);
        bool openedFirst = _drawer.IsOpen && _drawer.Events.Count == 0;
        _reading.Single()()();

        Assert.Multiple(() =>
        {
            Assert.That(openedFirst, Is.True);
            Assert.That(_drawer.Events.Single(), Does.EndWith("one was made"));
        });
    }

    [Test]
    public void AHistoryReadForACardNoLongerShown_IsNotPutOnTheNextOne()
    {
        _drawer.Show(_fixture.Card("one")!);
        _drawer.Show(_fixture.Card("two")!);
        _reading[1]()();
        _reading[0]()();

        Assert.That(_drawer.Events.Single(), Does.EndWith("two was made"));
    }
}
