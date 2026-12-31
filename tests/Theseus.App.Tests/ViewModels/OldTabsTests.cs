using Theseus.App.Services;
using Theseus.App.ViewModels;
using Theseus.Model.Layout;

namespace Theseus.Tests.ViewModels;

/// <summary>A Start says when a card's older tab is still open, having read the tabs with the launch and not on the press.</summary>
[TestFixture]
public class OldTabsTests
{
    private ShellFixture _fixture = null!;

    private ShellViewModel Shell => _fixture.Shell;

    [SetUp]
    public void SetUp()
    {
        _fixture = new ShellFixture(new DateTimeOffset(2026, 12, 30, 9, 0, 0, TimeSpan.Zero));
        _fixture.Card("forms");
        Shell.Reconcile.Run();
    }

    [TearDown]
    public void TearDown() => _fixture.Dispose();

    [Test]
    public void AStart_SaysTheOlderTabIsStillOpen()
    {
        _fixture.Terminals.Add(new TerminalWindow(nint.MaxValue, new LayoutRect(0, 0, 1200, 800), false, ["Card forms"]));

        Shell.StartCardCommand.Execute(Shell.Board.Card("forms"));

        Assert.That(Shell.Notice, Does.Contain("Card forms also has"));
    }

    [Test]
    public void AStart_ReadsTheTabsOffTheWindowsThread()
    {
        List<Func<LaunchOutcome>> launches = [];
        Shell.CardStarts.OffThread = (_, open) =>
        {
            launches.Add(open);

            return new TaskCompletionSource<LaunchOutcome>().Task;
        };
        int looked = 0;
        _fixture.Stores.Terminals = () =>
        {
            looked++;

            return [];
        };

        Shell.StartCardCommand.Execute(Shell.Board.Card("forms"));
        int onThePress = looked;
        launches.Single()();

        Assert.That((onThePress, looked), Is.EqualTo((0, 1)));
    }
}
