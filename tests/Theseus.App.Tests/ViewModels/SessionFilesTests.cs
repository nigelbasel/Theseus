using Theseus.App.ViewModels;
using Theseus.Model.Questions;

namespace Theseus.Tests.ViewModels;

[TestFixture]
[Apartment(ApartmentState.STA)]
public sealed class SessionFilesTests
{
    private static readonly DateTimeOffset Nine = new(2026, 12, 2, 9, 0, 0, TimeSpan.Zero);
    private const string Session = "a1b2c3d4-0000-4000-8000-000000000001";
    private ShellFixture _fixture = null!;

    [SetUp]
    public void SetUp()
    {
        _fixture = new ShellFixture(Nine);
        _fixture.Card("alpha", lastSessionId: Session);
        _fixture.Live(Session, "idle", Nine.AddMinutes(-10));
    }

    [TearDown]
    public void TearDown() => _fixture.Dispose();

    [Test]
    public void ARefresh_ReadsACardsQuestion_OffTheWindowsThread()
    {
        _fixture.Stores.Questions.Ask(new OwnerQuestion(Session, "Which one?", IsGuess: false, Nine));
        OnceTheLifecyclesAreRead(() => _fixture.Stores.Questions.Clear(Session));

        _fixture.Shell.Refresh();

        Assert.That(_fixture.Shell.Board.Card("alpha")!.Question?.Text, Is.EqualTo("Which one?"));
    }

    [Test]
    public void ARefresh_ReadsWhetherAStopWaits_OffTheWindowsThread()
    {
        _fixture.InstallHook();
        _fixture.Shell.Refresh();
        _fixture.Shell.StopCardCommand.Execute(_fixture.Shell.Board.Card("alpha")!);
        Assert.That(_fixture.Stores.StopRequests.Waiting(Session), Is.Not.Null);
        OnceTheLifecyclesAreRead(() => _fixture.Stores.StopRequests.Cancel(Session));

        _fixture.Shell.Refresh();

        Assert.That(_fixture.Shell.Board.Card("alpha")!.StopPending, Is.True);
    }

    // What a file says after it was read off the thread shows only if the window's thread read it again.
    private void OnceTheLifecyclesAreRead(Action change)
    {
        string reading = string.Empty;
        _fixture.Shell.Reconcile.ShowReading = step =>
        {
            reading = step;

            return new Nothing();
        };
        _fixture.Shell.ReadOffThread = read =>
        {
            Action apply = read();

            if (reading == "lifecycles")
            {
                change();
            }

            return Task.FromResult(apply);
        };
    }

    private sealed class Nothing : IDisposable
    {
        public void Dispose()
        {
        }
    }
}
