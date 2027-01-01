using Theseus.App.ViewModels;

namespace Theseus.Tests.ViewModels;

/// <summary>A card made around a running session is written in the background, once, and a write that fails is said.</summary>
[TestFixture]
public class NewCardsInBackgroundTests
{
    private const string Session = "11111111-2222-3333-4444-555555555555";
    private const string Name = "ledger-spike";

    private HeldReads _held = null!;
    private ShellFixture _fixture = null!;

    private ShellViewModel Shell => _fixture.Shell;

    private AdoptTarget NewCard => Shell.Sessions.Find(Session)!.AdoptTargets[0];

    [SetUp]
    public void SetUp()
    {
        _held = new HeldReads();
        _fixture = new ShellFixture(new DateTimeOffset(2026, 12, 17, 13, 36, 0, TimeSpan.Zero));
        _fixture.Card("one");
        _fixture.Live(Session, "waiting", _fixture.Clock.UtcNow.AddMinutes(-5), Name, _fixture.Folders.Data);
        Shell.Refresh();
    }

    [TearDown]
    public void TearDown() => _fixture.Dispose();

    [Test]
    public void ACardAroundARunningSession_PressedTwice_IsWrittenOnce_InTheBackground()
    {
        AdoptTarget make = NewCard;
        Shell.ReadOffThread = _held.Run;

        make.Command.Execute(null);
        make.Command.Execute(null);
        string[] atThePress = [.. _fixture.Plans.Keys()];
        _held.LandAll();

        Assert.Multiple(() =>
        {
            Assert.That(atThePress, Is.EqualTo(new[] { "one" }));
            Assert.That(_fixture.Plans.Keys(), Is.EquivalentTo(new[] { "one", Name }));
            Assert.That(Shell.Board.Card(Name)?.Workstream.LastSessionId, Is.EqualTo(Session));
        });
    }

    [Test]
    public void ACardThatCannotBeWritten_IsSaid_AndNoneIsShown()
    {
        AdoptTarget make = NewCard;
        Shell.ReadOffThread = _held.Run;
        make.Command.Execute(null);
        string folder = _fixture.Settings.Settings.PlanDirectory;
        Directory.Delete(folder, recursive: true);
        File.WriteAllText(folder, "a file where the plans go");

        _held.LandAll();

        Assert.Multiple(() =>
        {
            Assert.That(Shell.Notice, Does.StartWith($"{Name} was not made: "));
            Assert.That(Shell.Board.Card(Name), Is.Null);
        });
    }
}
