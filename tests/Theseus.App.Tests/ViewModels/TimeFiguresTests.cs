using Theseus.App.ViewModels;
using Theseus.Model.Reporting.Time;
using static Theseus.Tests.Reporting.Time.TimeFixtures;

namespace Theseus.Tests.ViewModels;

[TestFixture]
public sealed class TimeFiguresTests
{
    private static TimeTotals Totals() => new(Data(Facts([Machine("cache", At(9), At(11)), Attended("cache", At(9), At(10))])), []);

    [Test]
    public async Task TheAddingUp_IsHandedAwayFromTheWindowsThread()
    {
        bool isOff = false;
        bool wasOff = false;
        TimeFigures figures = new()
        {
            OffThread = read =>
            {
                isOff = true;
                TimeTotals totals = read();
                isOff = false;

                return Task.FromResult(totals);
            },
            AddUp = () =>
            {
                wasOff = isOff;

                return Totals();
            },
        };

        await figures.ReadAsync();

        Assert.That(wasOff, Is.True);
    }

    [Test]
    public async Task AReadingAskedForWhileOneIsUnderWay_IsNotStarted()
    {
        TaskCompletionSource<TimeTotals> first = new();
        int started = 0;
        TimeFigures figures = new()
        {
            OffThread = _ =>
            {
                started++;

                return first.Task;
            },
        };

        Task one = figures.ReadAsync();
        await figures.ReadAsync();
        first.SetResult(Totals());
        await one;

        Assert.That(started, Is.EqualTo(1));
    }

    [Test]
    public void AfterAReadingFails_TheNextOneRuns()
    {
        int tried = 0;
        TimeFigures figures = new() { AddUp = () => ++tried == 1 ? throw new IOException("locked") : Totals() };

        Assert.ThrowsAsync<IOException>(figures.ReadAsync);
        Assert.DoesNotThrowAsync(figures.ReadAsync);
        Assert.That(figures.Totals.ForCard("cache").MachineHours, Is.EqualTo(2));
    }

    [Test]
    public async Task EveryCardOnTheBoard_ShowsItsTime_AndACardWithNoneShowsNothing()
    {
        BoardViewModel board = new BoardFixture().With("cache").With("quiet").Board;
        board.Refresh();
        TimeFigures figures = new() { AddUp = Totals };

        await figures.ReadAsync();
        figures.Show(board);

        Assert.That(board.Cards.Select(card => (card.Key, card.Time.Text)),
            Is.EquivalentTo(new[] { ("cache", "You 1.0 h · Sessions 2.0 h"), ("quiet", string.Empty) }));
    }
}
