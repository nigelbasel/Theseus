using Theseus.App.ViewModels;
using Theseus.Tests.ViewModels;

namespace Theseus.Tests.Stopping;

/// <summary>A session whose request is saved is asked, though its terminal cannot be reached: the stop hook delivers the request.</summary>
[TestFixture]
public class UnreachableTerminalTests
{
    private static readonly DateTimeOffset Now = new(2026, 3, 4, 9, 0, 0, TimeSpan.Zero);
    private const string Session = "11111111-1111-1111-1111-111111111111";

    [Test]
    public void Pause_Stands_WhenTheRequestIsSavedAndTheTerminalFails()
    {
        using ShellFixture fixture = new(Now);
        fixture.Card("one", Session);
        fixture.InstallHook();
        fixture.Live(Session, "idle", Now.AddMinutes(-5));
        bool isTried = false;
        fixture.Stores.TypeInTab = (_, _, _, _) =>
        {
            isTried = true;

            throw new InvalidOperationException("The terminal has gone.");
        };
        fixture.Shell.Refresh();

        fixture.Shell.Board.Card("one")!.PauseCommand!.Execute(null);
        fixture.Dispatcher.RunAll();
        WorkstreamCardViewModel card = fixture.Shell.Board.Card("one")!;

        Assert.Multiple(() =>
        {
            Assert.That(isTried, Is.True);
            Assert.That(fixture.Stores.StopRequests.Waiting(Session), Is.Not.Null);
            Assert.That(card.Workstream.IsPaused, Is.True);
            Assert.That(fixture.Shell.Notice, Does.Not.Contain("was not asked"));
        });
    }
}
