using Theseus.App.ViewModels;
using Theseus.Tests.ViewModels;

namespace Theseus.Tests.Performance;

/// <summary>A card's changes, saved on a disk so slow that the owner has gone on to something else, are neither lost nor undone.</summary>
[TestFixture]
public class SlowCardSaveTests
{
    private ShellFixture _fixture = null!;
    private StandInWindow _window = null!;

    private ShellViewModel Shell => _fixture.Shell;

    [SetUp]
    public void SetUp()
    {
        _fixture = new ShellFixture(new DateTimeOffset(2026, 12, 31, 9, 0, 0, TimeSpan.Zero));
        _fixture.Card("card-00");
        _fixture.Card("card-01");
        Shell.Reconcile.Run();
        _window = new StandInWindow(_fixture.Dispatcher);
        _window.Settle(TimeSpan.FromMilliseconds(100));
    }

    [TearDown]
    public void TearDown() => _fixture.Dispose();

    [Test]
    public void APromptStillBeingSaved_IsKept_WhenAnotherCardIsArchivedMeanwhile()
    {
        TaskCompletionSource slowDisk = new();
        Shell.Drawer.OffThread = async (_, work) =>
        {
            await slowDisk.Task;
            work()();
        };
        Shell.SelectCardCommand.Execute(Card("card-00"));
        Shell.Drawer.EditSetupCommand.Execute(null);
        Shell.Drawer.Prompt = "Do something else.";
        Shell.Drawer.WindowGroup = "left";

        _window.Run(() => Shell.Drawer.SaveCommand.Execute(null));
        _window.Run(() => Shell.ArchiveCardCommand.Execute(Card("card-01")));
        Assert.That(_fixture.Plans.TryRead("card-00")!.Prompt, Is.Not.EqualTo("Do something else."), "the save was not held back");

        slowDisk.SetResult();
        _window.Settle(TimeSpan.FromMilliseconds(100));
        _window.Run(Shell.Refresh);

        Assert.That((Card("card-00").Workstream.Prompt, Card("card-00").Workstream.WindowGroup, _fixture.Plans.TryRead("card-00")!.Prompt),
            Is.EqualTo(("Do something else.", "left", "Do something else.")));
        Assert.That(Shell.Board.Card("card-01"), Is.Null);
    }

    private WorkstreamCardViewModel Card(string key) => Shell.Board.Card(key)!;
}
