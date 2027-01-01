using Theseus.App.ViewModels;
using Theseus.Model.Domain;
using Theseus.Model.Projects.UseCases;

namespace Theseus.Tests.ViewModels;

/// <summary>The mark that the owner stopped a card is taken back when its session could not be asked, and only by the press that made it.</summary>
[TestFixture]
public class StopNotAskedTests
{
    private const string Card = "member";

    private MemorySettingsStore _settings = null!;
    private CardRunCommands _commands = null!;
    private WorkstreamCardViewModel _card = null!;

    [SetUp]
    public void SetUp()
    {
        _settings = new MemorySettingsStore();
        BoardFixture board = new BoardFixture().With(Card);
        board.Board.Refresh();
        ProjectCardViewModel project = new("p", "Project P") { IsLive = true, MemberKeys = [Card] };
        _commands = new CardRunCommands(_settings, () => [project], new ProjectRun(board.Board.OnBoard, _settings, _ => { }, _ => { }, _ => { }),
            (_, _) => true, null, (_, _) => { }, _ => { });
        _card = board.Card(Card)!;
        _card.Lifecycle = SessionLifecycle.Running;
    }

    [Test]
    public void ThePressThatMarkedIt_TakesTheMarkBack()
    {
        _commands.StopCard(_card);
        _commands.NotStopped(Card);

        Assert.That(_settings.Read().CardsStoppedByOwner, Is.Empty);
    }

    [Test]
    public void APressWhileTheFirstIsStillBeingAsked_LeavesTheMarkToBeTakenBack()
    {
        _commands.IsBeingAsked = _ => true;
        _commands.StopCard(_card);
        _commands.StopCard(_card);
        _commands.NotStopped(Card);

        Assert.That(_settings.Read().CardsStoppedByOwner, Is.Empty);
    }

    [Test]
    public void ALaterPressThatFails_LeavesTheMarkOfTheStopThatWasAsked()
    {
        _commands.StopCard(_card);
        _commands.StopCard(_card);
        _commands.NotStopped(Card);

        Assert.That(_settings.Read().CardsStoppedByOwner, Is.EqualTo(new[] { Card }));
    }
}
