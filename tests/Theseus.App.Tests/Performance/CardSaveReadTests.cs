using Theseus.App.ViewModels;
using Theseus.Tests.ViewModels;

namespace Theseus.Tests.Performance;

/// <summary>
/// The window never freezes: a command that saves the board shows its change from the plans as last read, and reads no
/// plan file on the window's thread, however slow the disk is.
/// </summary>
[TestFixture]
public class CardSaveReadTests
{
    private static readonly DateTimeOffset Nine = new(2026, 12, 30, 9, 0, 0, TimeSpan.Zero);

    private ShellFixture _fixture = null!;
    private StandInWindow _window = null!;

    private ShellViewModel Shell => _fixture.Shell;

    [SetUp]
    public void SetUp()
    {
        _fixture = new ShellFixture(Nine);

        for (int card = 0; card < 12; card++)
        {
            _fixture.Card($"card-{card:00}");
        }

        Shell.Reconcile.Run();
        Shell.ReadOffThread = (_, read) => Task.Run(read);
        _window = new StandInWindow(_fixture.Dispatcher);
        _window.Settle(TimeSpan.FromMilliseconds(100));
        _fixture.ResetCounts();
    }

    [TearDown]
    public void TearDown()
    {
        _window.Settle(TimeSpan.FromMilliseconds(100));
        _fixture.Dispose();
    }

    [Test]
    public void ArchivingACard_TakesItOffTheBoardAtOnce_ReadingNoPlan()
    {
        Press(() => Shell.ArchiveCardCommand.Execute(Card("card-00")));

        Assert.That(Shell.Board.Card("card-00"), Is.Null);
        AssertNoPlanWasRead();
    }

    [Test]
    public void ArchivingTheTickedCards_LaysTheBoardOutOnce_ReadingNoPlan()
    {
        foreach (WorkstreamCardViewModel card in Shell.Board.Cards.Take(10))
        {
            card.IsSelected = true;
        }

        int laidOut = 0;
        Shell.Board.PropertyChanged += (_, changed) => laidOut += changed.PropertyName == nameof(BoardViewModel.Status) ? 1 : 0;

        Press(() => Shell.ArchiveSelectedCommand.Execute(null));

        Assert.That((Shell.Board.Cards.Count(), laidOut), Is.EqualTo((2, 1)));
        AssertNoPlanWasRead();
    }

    [Test]
    public void RestoringAnArchivedCard_BringsItBackAtOnce_ReadingNoPlan()
    {
        Press(() => Shell.ArchiveCardCommand.Execute(Card("card-00")));
        Settle();

        Press(() => Shell.Board.Restore(["card-00"]));

        Assert.That(Shell.Board.Card("card-00"), Is.Not.Null);
        AssertNoPlanWasRead();
    }

    [Test]
    public void RenamingATag_ShowsItAtOnce_ReadingNoPlan()
    {
        Shell.Board.Tags.Set([Card("card-00")], "old", on: true);

        Press(() => Shell.Board.Tags.Rename("old", "new"));

        Assert.That(Card("card-00").Tags, Is.EqualTo(new[] { "new" }));
        AssertNoPlanWasRead();
    }

    [Test]
    public void DeletingATag_ShowsItAtOnce_ReadingNoPlan()
    {
        Shell.Board.Tags.Set([Card("card-00")], "old", on: true);

        Press(() => Shell.Board.Tags.Delete("old"));

        Assert.That(Card("card-00").Tags, Is.Empty);
        AssertNoPlanWasRead();
    }

    [Test]
    public void ACardDeleted_StaysGone_WhenAnotherIsArchivedStraightAfter()
    {
        Press(() => Shell.Board.Remove(Card("card-00")));
        Press(() => Shell.ArchiveCardCommand.Execute(Card("card-01")));

        Assert.That((Shell.Board.Card("card-00"), Shell.Board.Card("card-01")), Is.EqualTo(((WorkstreamCardViewModel?)null, (WorkstreamCardViewModel?)null)));
        AssertNoPlanWasRead();
    }

    [Test]
    public void AChangedPrompt_StaysChanged_WhenAnotherCardIsArchivedStraightAfter()
    {
        Shell.SelectCardCommand.Execute(Card("card-00"));
        Shell.Drawer.EditSetupCommand.Execute(null);
        Shell.Drawer.Prompt = "Do something else.";

        _window.Run(() => Shell.Drawer.SaveCommand.Execute(null));
        Press(() => Shell.ArchiveCardCommand.Execute(Card("card-01")));
        _window.RunToEnd(() => WaitFor(() => Card("card-00").Workstream.Prompt == "Do something else."));
        Settle();

        Assert.That(Card("card-00").Workstream.Prompt, Is.EqualTo("Do something else."));
        AssertNoPlanWasRead();
    }

    [TestCase(nameof(WorkstreamCardViewModel.PauseCommand))]
    [TestCase(nameof(WorkstreamCardViewModel.ToggleBlockedCommand))]
    [TestCase(nameof(WorkstreamCardViewModel.ToggleReopenTomorrowCommand))]
    public void MarkingACard_ReadsNoPlan(string command)
    {
        WorkstreamCardViewModel card = Card("card-00");

        Press(() => ((System.Windows.Input.ICommand)typeof(WorkstreamCardViewModel).GetProperty(command)!.GetValue(card)!).Execute(null));

        AssertNoPlanWasRead();
    }

    [Test]
    public void OpeningNewWorkstream_SuggestsAFolder_ReadingNoPlan()
    {
        Press(() => Shell.NewWorkstream.OpenCommand.Execute(null));

        Assert.That((Shell.NewWorkstream.IsOpen, Shell.NewWorkstream.WorkingDirectoryExists), Is.EqualTo((true, true)));
        AssertNoPlanWasRead();
    }

    [Test]
    public void CreatingAWorkstream_NeverTakesTheNameOfAPlanTheBoardHasNotReadYet()
    {
        Press(() =>
        {
            Shell.NewWorkstream.OpenCommand.Execute(null);
            Shell.NewWorkstream.Title = "Brand new";
            Shell.NewWorkstream.Prompt = "Carry on.";
            Shell.NewWorkstream.StartNow = false;
        });
        _fixture.Plans.Write("brand-new", _fixture.Plans.TryRead("card-00")! with { Prompt = "Another session's." });

        Press(() => Shell.NewWorkstream.CreateCommand.Execute(null));
        Assert.That(SpinWait.SpinUntil(() =>
        {
            Settle();

            return !Shell.NewWorkstream.IsMaking;
        }, TimeSpan.FromSeconds(30)), Is.True, "the workstream was never made");

        Assert.That((_fixture.Plans.TryRead("brand-new")!.Prompt, _fixture.Plans.TryRead("brand-new-2")?.Prompt),
            Is.EqualTo(("Another session's.", "Carry on.")));
        Assert.That(Shell.NewWorkstream.IsOpen, Is.False);
    }

    private void Press(Action press)
    {
        _fixture.ResetCounts();
        _window.Run(press);
    }

    private static async Task WaitFor(Func<bool> isSo)
    {
        while (!isSo())
        {
            await Task.Delay(20);
        }
    }

    private void Settle() => _window.Settle(TimeSpan.FromMilliseconds(300));

    private WorkstreamCardViewModel Card(string key) => Shell.Board.Card(key)!;

    private void AssertNoPlanWasRead() => Assert.That(_fixture.PlanReadsOnTheWindow, Is.Zero, "plan reads on the window's thread");
}
