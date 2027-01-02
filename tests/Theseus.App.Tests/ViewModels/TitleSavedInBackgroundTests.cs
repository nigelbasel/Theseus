using Theseus.App.ViewModels;

namespace Theseus.Tests.ViewModels;

/// <summary>A card's new title shows from the press on, is written to its plan in the background, and is taken back when it cannot be.</summary>
[TestFixture]
public class TitleSavedInBackgroundTests
{
    private HeldReads _held = null!;
    private ShellFixture _fixture = null!;

    private ShellViewModel Shell => _fixture.Shell;

    private string Written => _fixture.Plans.TryRead("one")!.Title;

    [SetUp]
    public void SetUp()
    {
        _held = new HeldReads();
        _fixture = new ShellFixture(new DateTimeOffset(2026, 12, 31, 9, 0, 0, TimeSpan.Zero));
        _fixture.Card("one");
        Shell.Refresh();
        Shell.SelectCardCommand.Execute(Shell.Board.Card("one"));
        Shell.ReadOffThread = _held.Run;
    }

    [TearDown]
    public void TearDown() => _fixture.Dispose();

    [Test]
    public void ANewTitle_ShowsFromThePressOn_AndIsWrittenInTheBackground()
    {
        string before = Written;
        Shell.Drawer.Title = "Renamed";
        string atThePress = Shell.Board.Card("one")!.Title;
        Shell.Board.Refresh();
        string laidOutAgain = Shell.Board.Card("one")!.Title;
        string writtenByThen = Written;
        _held.LandAll();

        Assert.Multiple(() =>
        {
            Assert.That((atThePress, laidOutAgain, writtenByThen), Is.EqualTo(("Renamed", "Renamed", before)));
            Assert.That((Shell.Board.Card("one")!.Title, Written), Is.EqualTo(("Renamed", "Renamed")));
        });
    }

    [Test]
    public void ATitleTypedOnWhileItIsBeingWritten_EndsAsTheLastOne()
    {
        Shell.Drawer.Title = "Renamed";
        Shell.Drawer.Title = "Renamed twice";
        _held.LandAll();

        Assert.That((Shell.Board.Card("one")!.Title, Shell.Drawer.Title, Written), Is.EqualTo(("Renamed twice", "Renamed twice", "Renamed twice")));
    }

    [Test]
    public void ATitleThatCannotBeWritten_IsTakenBack_OnTheCardAndWhereItWasTyped_AndSaid()
    {
        string before = Written;
        Shell.Drawer.Title = "Renamed";

        using (new FileStream(_fixture.Plans.PathFor("one"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            _held.LandAll();
        }

        Assert.Multiple(() =>
        {
            Assert.That((Shell.Board.Card("one")!.Title, Shell.Drawer.Title, Written), Is.EqualTo((before, before, before)));
            Assert.That(Shell.Notice, Does.Contain("not saved").IgnoreCase);
        });
    }

    [Test]
    public void TwoTitlesThatCannotBeWritten_AreBothTakenBack()
    {
        string before = Written;
        Shell.Drawer.Title = "Renamed";
        Shell.Drawer.Title = "Renamed twice";

        using (new FileStream(_fixture.Plans.PathFor("one"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            _held.LandAll();
        }

        Assert.That((Shell.Board.Card("one")!.Title, Shell.Drawer.Title, Written), Is.EqualTo((before, before, before)));
    }

    [Test]
    public void ATitleAndASetup_SavedTogether_BothStand()
    {
        Shell.Drawer.Title = "Renamed";
        Shell.Drawer.EditSetupCommand.Execute(null);
        Shell.Drawer.Prompt = "Do something else.";
        Shell.Drawer.SaveCommand.Execute(null);
        _held.LandAll();

        Assert.That((_fixture.Plans.TryRead("one")!.Title, _fixture.Plans.TryRead("one")!.Prompt), Is.EqualTo(("Renamed", "Do something else.")));
    }
}
