using Theseus.App.ViewModels;

namespace Theseus.Tests.ViewModels;

/// <summary>What was typed on a card is neither lost nor undone by what is done to the card while its file is still being written.</summary>
[TestFixture]
public class CardSavesInBackgroundTests
{
    private HeldReads _held = null!;
    private ShellFixture _fixture = null!;

    private ShellViewModel Shell => _fixture.Shell;

    private WorkstreamCardViewModel Card => Shell.Board.Card("one")!;

    private string Written => _fixture.Plans.TryRead("one")!.Prompt;

    [SetUp]
    public void SetUp()
    {
        _held = new HeldReads();
        _fixture = new ShellFixture(new DateTimeOffset(2026, 12, 31, 9, 0, 0, TimeSpan.Zero));
        _fixture.Card("one");
        _fixture.Card("two");
        Shell.Refresh();
        Shell.SelectCardCommand.Execute(Card);
        Shell.ReadOffThread = _held.Run;
    }

    [TearDown]
    public void TearDown() => _fixture.Dispose();

    [Test]
    public void TheCard_ShowsWhatWasTyped_FromThePressOn_HoweverOftenTheBoardIsLaidOut()
    {
        Save("Do something else.", "left");
        string atThePress = Card.Workstream.Prompt;
        Shell.ArchiveCardCommand.Execute(Shell.Board.Card("two"));
        Shell.Board.Refresh();
        string laidOutAgain = Card.Workstream.Prompt;
        string writtenByThen = Written;
        _held.LandAll();

        Assert.Multiple(() =>
        {
            Assert.That((atThePress, laidOutAgain, writtenByThen), Is.EqualTo(("Do something else.", "Do something else.", "Carry on.")));
            Assert.That((Card.Workstream.Prompt, Card.Workstream.WindowGroup, Written), Is.EqualTo(("Do something else.", "left", "Do something else.")));
        });
    }

    [Test]
    public void ASecondSave_WhileTheFirstIsBeingWritten_IsWrittenAfterIt()
    {
        Save("First.");
        Save("Second.");
        _held.LandAll();

        Assert.That((Card.Workstream.Prompt, Written, Shell.Drawer.IsSetupDirty), Is.EqualTo(("Second.", "Second.", false)));
    }

    [Test]
    public void ASecondSave_IsStillWritten_WhenTheFirstFails()
    {
        Save("First.");
        Save("Second.");

        using (new FileStream(_fixture.Plans.PathFor("one"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            _held.LandOne();
        }

        string afterTheFailure = Card.Workstream.Prompt;
        _held.LandAll();

        Assert.That((afterTheFailure, Card.Workstream.Prompt, Written), Is.EqualTo(("Second.", "Second.", "Second.")));
    }

    [Test]
    public void TheDialog_OpenedAgainWhileTheSaveIsBeingWritten_HoldsWhatWasTyped()
    {
        Save("Do something else.");
        Shell.SelectCardCommand.Execute(Shell.Board.Card("two"));
        Shell.SelectCardCommand.Execute(Card);
        Shell.Drawer.EditSetupCommand.Execute(null);
        Shell.Drawer.CancelSetupCommand.Execute(null);
        string held = Shell.Drawer.Prompt;
        _held.LandAll();

        Assert.That((held, Shell.Drawer.Prompt, Shell.Drawer.IsSetupDirty), Is.EqualTo(("Do something else.", "Do something else.", false)));
    }

    [Test]
    public void ACardDeleted_WhileItIsBeingSaved_StaysDeleted()
    {
        Save("Do something else.");
        Shell.Drawer.DeleteCommand.Execute(null);
        Shell.Drawer.ConfirmDeleteCommand.Execute(null);
        _held.LandAll();
        Shell.Board.Refresh();

        Assert.That((Shell.Board.Card("one"), _fixture.Plans.TryRead("one")), Is.EqualTo(((object?)null, (object?)null)));
        Assert.That(Shell.Board.Stored("one"), Is.Null);
    }

    [Test]
    public void ACardArchivedAndRestored_WhileItIsBeingSaved_StaysRestored_WithWhatWasTyped()
    {
        Save("Do something else.", "left");
        Shell.ArchiveCardCommand.Execute(Card);
        Shell.Board.Restore(["one"]);
        _held.LandAll();
        Shell.Board.Refresh();

        Assert.That((Card.Workstream.IsArchived, Card.Workstream.Prompt, Card.Workstream.WindowGroup), Is.EqualTo((false, "Do something else.", "left")));
    }

    [Test]
    public void ACardArchived_WhileItIsBeingSaved_StaysArchived_WithWhatWasTyped()
    {
        Save("Do something else.", "left");
        Shell.ArchiveCardCommand.Execute(Card);
        _held.LandAll();
        Shell.Board.Refresh();

        Assert.That((Shell.Board.Stored("one")!.IsArchived, Shell.Board.Stored("one")!.Prompt, Shell.Board.Stored("one")!.WindowGroup),
            Is.EqualTo((true, "Do something else.", "left")));
    }

    private void Save(string prompt, string window = "")
    {
        Shell.Drawer.EditSetupCommand.Execute(null);
        Shell.Drawer.Prompt = prompt;
        Shell.Drawer.WindowGroup = window;
        Shell.Drawer.SaveCommand.Execute(null);
    }
}
