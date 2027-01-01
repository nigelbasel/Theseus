using Theseus.App.ViewModels;
using Theseus.Model.Board;

namespace Theseus.Tests.ViewModels;

/// <summary>The board's one filter: Worked on, what Hide the rest leaves, Clear all, and a filter worked out away from the window's thread.</summary>
[TestFixture]
public class BoardFilterTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);
    private static readonly WorkedOn LastWeek = WorkedOn.Choices.Single(choice => choice.Label == "Last week");

    private static BoardFixture Board()
    {
        BoardFixture fixture = new BoardFixture().With("recent").With("old", column: "Done", area: "Dev").With("never").Tag("old", "blue");
        fixture.Board.Refresh();
        fixture.Board.Filtering.Now = () => Now;
        fixture.Board.Filtering.LastOpen = key => key switch
        {
            "recent" => Now.AddDays(-2),
            "old" => Now.AddDays(-40),
            _ => null,
        };

        return fixture;
    }

    private static IEnumerable<string> Shown(BoardFixture fixture) => fixture.Board.ShownItems.Select(item => item.Title);

    private static IEnumerable<string> Dimmed(BoardFixture fixture) => fixture.Board.Cards.Where(card => card.IsSearchDimmed).Select(card => card.Key);

    [Test]
    public void WorkedOn_DimsWhatHadNoSessionOpenInThePeriod()
    {
        BoardFixture fixture = Board();

        fixture.Board.Search.WorkedOn = LastWeek;

        Assert.That(Dimmed(fixture), Is.EquivalentTo(new[] { "old", "never" }));
    }

    [Test]
    public void WorkedOn_OffersIncludeArchived_ForAnArchivedCardWorkedOnInThePeriod()
    {
        BoardFixture fixture = new BoardFixture().With("recent").With("archived-today").Archive("archived-today");
        fixture.Board.Filtering.Now = () => Now;
        fixture.Board.Filtering.LastOpen = key => key == "archived-today" ? Now.AddHours(-3) : null;
        fixture.Board.Refresh();

        fixture.Board.Search.WorkedOn = LastWeek;

        Assert.That(fixture.Board.Search.ShowsIncludeArchived, Is.True);
    }

    [Test]
    public void WorkedOn_WithHideTheRest_LeavesOnlyWhatWasWorkedOn()
    {
        BoardFixture fixture = Board();

        fixture.Board.Search.WorkedOn = LastWeek;
        fixture.Board.Search.HideRest = true;

        Assert.That(Shown(fixture), Is.EqualTo(new[] { "recent" }));
    }

    [Test]
    public void HideTheRest_WithOnlyActiveOnly_HidesTheRowsAndColumnsLeftEmpty()
    {
        BoardFixture fixture = Board();
        fixture.Board.WaitsOnOwner = key => key == "old";
        fixture.Board.ShowsActiveOnly = true;

        fixture.Board.Search.HideRest = true;

        Assert.Multiple(() =>
        {
            Assert.That(fixture.Board.Rows.Where(row => row.IsShown).Select(row => row.Area), Is.EqualTo(new[] { "Dev" }));
            Assert.That(fixture.Board.StageHeaders.Where(header => header.IsShown).Select(header => header.Stage), Is.EqualTo(new[] { "Done" }));
        });
    }

    [Test]
    public void Clear_PutsWorkedOnBackToAnyTime()
    {
        BoardFixture fixture = Board();
        fixture.Board.Search.WorkedOn = LastWeek;

        fixture.Board.Search.Clear();

        Assert.Multiple(() =>
        {
            Assert.That(fixture.Board.Search.WorkedOn, Is.EqualTo(WorkedOn.AnyTime));
            Assert.That(Dimmed(fixture), Is.Empty);
        });
    }

    [Test]
    public void HideTheRest_HidesTheRowsAndColumnsLeftEmpty_AndClearingBringsThemBack()
    {
        BoardFixture fixture = Board();
        fixture.Board.Search.Text = "old";
        fixture.Board.Search.HideRest = true;

        Assert.Multiple(() =>
        {
            Assert.That(fixture.Board.Rows.Where(row => row.IsShown).Select(row => row.Area), Is.EqualTo(new[] { "Dev" }));
            Assert.That(fixture.Board.StageHeaders.Where(header => header.IsShown).Select(header => header.Stage), Is.EqualTo(new[] { "Done" }));
            Assert.That(fixture.Board.Rows.SelectMany(row => row.Cells).Where(cell => cell.IsShown).Select(cell => cell.Heading).Distinct(),
                Is.EqualTo(new[] { "Done" }));
        });

        fixture.Board.Search.Clear();

        Assert.Multiple(() =>
        {
            Assert.That(fixture.Board.Rows.Select(row => row.IsShown), Is.All.True);
            Assert.That(fixture.Board.StageHeaders.Select(header => header.IsShown), Is.All.True);
        });
    }

    [Test]
    public void Dimming_LeavesEveryRowAndColumn()
    {
        BoardFixture fixture = Board();

        fixture.Board.Search.Text = "old";

        Assert.That(fixture.Board.StageHeaders.Select(header => header.IsShown), Is.All.True);
    }

    [Test]
    public void ClearAllTags_UnticksThem_AndTakesTypedOnesOutOfTheBox()
    {
        BoardFixture fixture = Board();
        fixture.Board.Search.Text = "recent #blue";
        fixture.Board.Search.FilterByTag("green");

        fixture.Board.Search.ClearTagsCommand.Execute(null);

        Assert.Multiple(() =>
        {
            Assert.That(fixture.Board.Search.TickedTags, Is.Empty);
            Assert.That(fixture.Board.Search.Text, Is.EqualTo("recent"));
            Assert.That(fixture.Board.Search.ClearTagsCommand.CanExecute(null), Is.False);
        });
    }

    [Test]
    public void AFilter_IsWorkedOutAwayFromTheWindow_AndTheLastChosenWins()
    {
        BoardFixture fixture = Board();
        List<(Func<Action> Read, TaskCompletionSource<Action> Done)> reads = [];
        fixture.Board.Filtering.ReadOffThread = (_, read) =>
        {
            TaskCompletionSource<Action> done = new();
            reads.Add((read, done));

            return done.Task;
        };

        fixture.Board.Search.Text = "old";
        fixture.Board.Search.Text = "recent";

        Assert.That(Dimmed(fixture), Is.Empty, "nothing is shown until it is worked out");

        reads[1].Done.SetResult(reads[1].Read());
        reads[0].Done.SetResult(reads[0].Read());

        Assert.That(Dimmed(fixture), Is.EquivalentTo(new[] { "old", "never" }));
    }

    [Test]
    public void AFilterBeingWorkedOut_IsSaidOnTheBusyLine_UntilItIsShown()
    {
        BoardFixture fixture = Board();
        List<string> busy = [];
        TaskCompletionSource<Action> done = new();
        Func<Action>? pending = null;
        fixture.Board.Filtering.Busy = what =>
        {
            busy.Add(what);

            return new BusyScope(null, () => busy.Remove(what));
        };
        fixture.Board.Filtering.ReadOffThread = (_, read) =>
        {
            pending = read;

            return done.Task;
        };

        fixture.Board.Search.Text = "old";

        Assert.That(busy, Is.EqualTo(new[] { "Filtering the board…" }));

        done.SetResult(pending!());

        Assert.That(busy, Is.Empty);
    }

    [Test]
    public void TheWorkedOnMenu_TicksTheChoiceInUse_AndChoosesOne()
    {
        BoardFixture fixture = Board();
        WorkedOnChoiceViewModel week = fixture.Board.Search.WorkedOnMenu.Single(choice => choice.Choice == LastWeek);

        week.IsChecked = true;

        Assert.Multiple(() =>
        {
            Assert.That(fixture.Board.Search.WorkedOn, Is.EqualTo(LastWeek));
            Assert.That(fixture.Board.Search.WorkedOnMenu.Where(choice => choice.IsChecked).Select(choice => choice.Header), Is.EqualTo(new[] { "Last _week" }));
        });
    }

    [Test]
    public void EachWorkedOnChoice_HasAnAccessKeyOfItsOwn()
    {
        BoardFixture fixture = Board();

        IEnumerable<char> keys = fixture.Board.Search.WorkedOnMenu.Select(choice => char.ToUpperInvariant(choice.Header[choice.Header.IndexOf('_') + 1]));

        Assert.That(keys, Is.Unique);
    }

    [Test]
    public void AFilterThatAsksTheSame_IsNotWorkedOutAgain()
    {
        BoardFixture fixture = Board();
        fixture.Board.Search.Text = "old";
        int reads = 0;
        fixture.Board.Filtering.ReadOffThread = (_, read) =>
        {
            reads++;

            return Task.FromResult(read());
        };

        fixture.Board.Search.Text = "old ";

        Assert.That(reads, Is.Zero);
    }
}
