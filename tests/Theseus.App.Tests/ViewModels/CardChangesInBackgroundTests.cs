using Theseus.App.ViewModels;
using Theseus.Model.Stopping;

namespace Theseus.Tests.ViewModels;

/// <summary>Saving a card's details and renaming its handover file give the window back at once, and leave the card as it was when they fail.</summary>
[TestFixture]
public class CardChangesInBackgroundTests
{
    private const string Key = "one";

    private HeldReads _held = null!;
    private ShellFixture _fixture = null!;

    private ShellViewModel Shell => _fixture.Shell;

    private WorkstreamCardViewModel Card => Shell.Board.Card(Key)!;

    [SetUp]
    public void SetUp()
    {
        _held = new HeldReads();
        _fixture = new ShellFixture(new DateTimeOffset(2026, 12, 17, 13, 36, 0, TimeSpan.Zero));
        _fixture.Card(Key);
        Shell.Refresh();
    }

    [TearDown]
    public void TearDown() => _fixture.Dispose();

    [Test]
    public void SavingACardsDetails_WritesItsPlanInTheBackground_ThenShowsIt()
    {
        Edit("Look again.");

        Shell.Drawer.SaveCommand.Execute(null);
        string atThePress = _fixture.Plans.TryRead(Key)!.Prompt;
        _held.LandAll();

        Assert.Multiple(() =>
        {
            Assert.That(atThePress, Is.EqualTo("Carry on."));
            Assert.That(_fixture.Plans.TryRead(Key)!.Prompt, Is.EqualTo("Look again."));
            Assert.That(Card.Workstream.Prompt, Is.EqualTo("Look again."));
            Assert.That(Shell.Drawer.IsSetupDirty, Is.False);
        });
    }

    [Test]
    public void ASaveThatFails_SaysSo_AndLeavesTheCardAsItWas_WithWhatWasTypedStillThere()
    {
        Edit("Look again.");
        string plan = _fixture.Plans.PathFor(Key);
        Shell.Drawer.SaveCommand.Execute(null);

        using (new FileStream(plan, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            _held.LandAll();
        }

        Assert.Multiple(() =>
        {
            Assert.That(Shell.Notice, Does.StartWith("Card one was not saved: "));
            Assert.That(Card.Workstream.Prompt, Is.EqualTo("Carry on."));
            Assert.That(Shell.Drawer.Prompt, Is.EqualTo("Look again."));
            Assert.That(Shell.Drawer.IsSetupDirty, Is.True);
        });
    }

    [Test]
    public void RenamingAHandover_Twice_MovesItOnce_InTheBackground()
    {
        string before = Handover();
        string after = HandoffRename.Target(before, Card.Title);

        Card.RenameHandoffCommand!.Execute(null);
        Card.RenameHandoffCommand.Execute(null);
        bool isMovedAtThePress = File.Exists(after);
        _held.LandAll();

        Assert.Multiple(() =>
        {
            Assert.That(isMovedAtThePress, Is.False);
            Assert.That(File.Exists(after), Is.True);
            Assert.That(File.Exists(before), Is.False);
            Assert.That(Card.Workstream.StatusDocumentPath, Is.EqualTo(after));
            Assert.That(Shell.Notice, Is.EqualTo($"Renamed Card one's handover file to {Path.GetFileName(after)}."));
        });
    }

    [Test]
    public void ARenameThatFails_SaysSo_AndTheCardKeepsItsHandover()
    {
        string before = Handover();
        Card.RenameHandoffCommand!.Execute(null);

        using (new FileStream(before, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            _held.LandAll();
        }

        Assert.Multiple(() =>
        {
            Assert.That(Shell.Notice, Does.StartWith("Card one's handover file could not be renamed: "));
            Assert.That(HandoffPath.For(Card.Workstream), Is.EqualTo(before));
        });
    }

    private void Edit(string prompt)
    {
        Shell.SelectCardCommand.Execute(Card);
        Shell.Drawer.EditSetupCommand.Execute(null);
        Shell.Drawer.Prompt = prompt;
        Shell.ReadOffThread = _held.Run;
    }

    private string Handover()
    {
        string file = Path.Combine(_fixture.Folders.Data, "HANDOFF-an-old-name.md");
        File.WriteAllText(file, "# Handover");
        Card.Workstream = Card.Workstream with { StatusDocumentPath = file };
        Shell.Board.Persist(Card);
        Shell.ReadOffThread = _held.Run;

        return file;
    }
}
