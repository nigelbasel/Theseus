using Theseus.App.Services;
using Theseus.App.ViewModels;
using Theseus.Model.Stopping;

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
    public void ACardDeleted_WhileItIsBeingSaved_IsKept_WhenItsStartIsStillUnderWay()
    {
        TaskCompletionSource<LaunchOutcome> opening = new();
        Shell.CardStarts.OffThread = (_, _) => opening.Task;
        Save("Do something else.");
        Shell.Drawer.DeleteCommand.Execute(null);
        Shell.Drawer.ConfirmDeleteCommand.Execute(null);
        Shell.StartCardCommand.Execute(Card);
        Assert.That((Shell.CardStarts.IsStarting("one"), Card.IsLive), Is.EqualTo((true, false)), "the card is not still starting");
        _held.LandAll();

        Assert.That((Shell.Board.Card("one") is not null, _fixture.Plans.TryRead("one")?.Prompt), Is.EqualTo((true, "Do something else.")));
        Assert.That(Shell.Notice, Does.Contain("was not deleted"));
    }

    [Test]
    public void ACardStillStarting_IsNotDeleted()
    {
        TaskCompletionSource<LaunchOutcome> opening = new();
        Shell.CardStarts.OffThread = (_, _) => opening.Task;
        Shell.StartCardCommand.Execute(Card);
        Shell.Drawer.DeleteCommand.Execute(null);
        Shell.Drawer.ConfirmDeleteCommand.Execute(null);
        _held.LandAll();

        Assert.That((Shell.Board.Card("one") is not null, _fixture.Plans.TryRead("one") is not null), Is.EqualTo((true, true)));
        Assert.That(Shell.Notice, Does.Contain("was not deleted"));
    }

    [Test]
    public void ACardDeleted_WhileItIsBeingSaved_IsKept_WhenItWasStartedMeanwhile()
    {
        const string running = "a1b2c3d4-0000-4000-8000-000000000001";
        Save("Do something else.");
        Shell.Drawer.DeleteCommand.Execute(null);
        Shell.Drawer.ConfirmDeleteCommand.Execute(null);
        Shell.ReadOffThread = null;
        _fixture.Plans.Update("one", plan => plan with { ResumeSessionId = running });
        _fixture.Live(running, "busy", _fixture.Clock.UtcNow);
        Shell.Refresh();
        Assert.That(Card.IsLive, Is.True, "the card was never started");
        Shell.ReadOffThread = _held.Run;
        _held.LandAll();

        Assert.That((Shell.Board.Card("one")?.IsLive, Written), Is.EqualTo(((bool?)true, "Do something else.")));
        Assert.That(Shell.Notice, Does.Contain("was not deleted"));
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

    [Test]
    public void ACardRestoredFromTheArchivedCards_WhileItIsBeingSaved_StaysRestored()
    {
        Save("Do something else.", "left");
        Shell.ArchiveCardCommand.Execute(Card);
        Shell.Board.ShowArchived = true;
        Shell.Board.Restore(["one"]);
        _held.LandAll();
        Shell.Board.ShowArchived = false;
        _held.LandAll();

        Assert.That((Card.Workstream.IsArchived, Card.Workstream.Prompt, Card.Workstream.WindowGroup), Is.EqualTo((false, "Do something else.", "left")));
    }

    [Test]
    public void WhatElseChangesOnTheCard_WhileItIsBeingSaved_IsKept()
    {
        Save("Do something else.");
        Shell.Board.Change("one", now => now with { StatusDocumentPath = "HANDOFF-renamed.md" });
        _fixture.Plans.Update("one", plan => plan with { AddDirs = ["a-worktree"] });
        Shell.Board.Refresh();
        _held.LandAll();
        Shell.Board.Refresh();

        Assert.Multiple(() =>
        {
            Assert.That(Card.Workstream.StatusDocumentPath, Is.EqualTo("HANDOFF-renamed.md"));
            Assert.That(Card.Workstream.AddDirectories, Is.EqualTo(new[] { "a-worktree" }));
            Assert.That(Card.Workstream.Prompt, Is.EqualTo("Do something else."));
        });
    }

    [Test]
    public void ASaveThatFails_AfterTheCardWasMarked_KeepsTheMark_AndNothingThatWasTyped()
    {
        Save("Do something else.", "left");
        Card.ToggleBlockedCommand!.Execute(null);

        using (new FileStream(_fixture.Plans.PathFor("one"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            _held.LandAll();
        }

        Shell.Board.Refresh();

        Assert.Multiple(() =>
        {
            Assert.That((Card.Workstream.IsBlocked, Card.Workstream.Prompt, Card.Workstream.WindowGroup), Is.EqualTo((true, "Carry on.", (string?)null)));
            Assert.That((Shell.Drawer.Prompt, Shell.Drawer.IsSetupDirty), Is.EqualTo(("Do something else.", true)));
        });
    }

    [Test]
    public void ACardWhosePlanFileIsGone_KeepsItsFolders_WhenItsPromptIsSaved()
    {
        Shell.ReadOffThread = null;
        _fixture.Plans.Update("one", plan => plan with { AddDirs = ["a-folder"] });
        Shell.Refresh();
        Shell.ReadOffThread = _held.Run;
        Shell.Drawer.CancelSetupCommand.Execute(null);
        File.Delete(_fixture.Plans.PathFor("one"));

        Save("Do something else.");
        _held.LandAll();

        Assert.That(_fixture.Plans.TryRead("one")!.AddDirs, Is.EqualTo(new[] { "a-folder" }));
    }

    [Test]
    public void ACardArchivedAndRestored_WhileItsHandoverIsRenamed_StaysRestored_WithTheNewName()
    {
        string before = Path.Combine(_fixture.Folders.Data, "HANDOFF-an-old-name.md");
        File.WriteAllText(before, "# Handover");
        Shell.Board.Change("one", now => now with { StatusDocumentPath = before });
        Card.RenameHandoffCommand!.Execute(null);
        Shell.ArchiveCardCommand.Execute(Card);
        Shell.Board.Restore(["one"]);
        _held.LandAll();
        Shell.Board.Refresh();

        Assert.That((Card.Workstream.IsArchived, Card.Workstream.StatusDocumentPath), Is.EqualTo((false, HandoffRename.Target(before, Card.Title))));
    }

    [Test]
    public void TwoCardsGivenOneSession_StraightAfterEachOther_BothFollowIt()
    {
        const string running = "a1b2c3d4-0000-4000-8000-000000000002";
        Shell.ReadOffThread = null;
        _fixture.Live(running, "idle", _fixture.Clock.UtcNow.AddMinutes(-10));
        Shell.Refresh();
        AdoptTarget[] targets = [.. Shell.Sessions.Find(running)!.AdoptTargets.Where(each => each.Title.StartsWith("Card ", StringComparison.Ordinal))];
        Shell.ReadOffThread = _held.Run;

        foreach (AdoptTarget target in targets)
        {
            target.Command.Execute(null);
        }

        _held.LandAll();

        Assert.That((_fixture.Plans.TryRead("one")!.ResumeSessionId, _fixture.Plans.TryRead("two")!.ResumeSessionId), Is.EqualTo((running, running)));
    }

    private void Save(string prompt, string window = "")
    {
        Shell.Drawer.EditSetupCommand.Execute(null);
        Shell.Drawer.Prompt = prompt;
        Shell.Drawer.WindowGroup = window;
        Shell.Drawer.SaveCommand.Execute(null);
    }
}
