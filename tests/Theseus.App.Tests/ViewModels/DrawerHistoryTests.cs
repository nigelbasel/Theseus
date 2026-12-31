using Theseus.Model.Domain;

namespace Theseus.Tests.ViewModels;

/// <summary>What the details panel says of a card's runs while they are being read.</summary>
[TestFixture]
public class DrawerHistoryTests
{
    private readonly TaskCompletionSource _read = new();
    private ShellFixture _fixture = null!;

    [SetUp]
    public void SetUp()
    {
        _fixture = new ShellFixture(new DateTimeOffset(2026, 12, 30, 9, 0, 0, TimeSpan.Zero));
        _fixture.Card("one");
        _fixture.Shell.Refresh();
    }

    [TearDown]
    public void TearDown() => _fixture.Dispose();

    [Test]
    public void ACardWithNoRuns_SaysSo_OnlyOnceTheyAreRead()
    {
        Action? land = null;
        _fixture.Shell.Drawer.OffThread = (_, read) =>
        {
            land = read();

            return _read.Task;
        };

        _fixture.Shell.SelectCardCommand.Execute(_fixture.Shell.Board.Cards.First());
        bool whileReading = _fixture.Shell.Drawer.HasNoRuns;
        land!();

        Assert.That(whileReading, Is.False);
        Assert.That(_fixture.Shell.Drawer.HasNoRuns, Is.True);
    }
}
