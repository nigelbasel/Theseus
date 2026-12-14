using System.ComponentModel;
using Theseus.App.ViewModels;
using Theseus.Tests.Projects;
using Theseus.ViewModels.Primitives;

namespace Theseus.Tests.ViewModels;

/// <summary>
/// The Workstream menu acts on the one card selected, on the board or in a project, through that card's own commands,
/// and greys each command with its reason when there is not exactly one card or the card's command cannot run.
/// </summary>
[TestFixture]
public class ChosenCardCommandsTests
{
    private const string NoneReason = "Select a workstream first";

    private readonly List<WorkstreamCardViewModel> _chosen = [];
    private readonly CommandSet _commands = new();
    private readonly List<WorkstreamCardViewModel> _deleted = [];
    private readonly List<object?> _focused = [];
    private ChosenCardCommands _menu = null!;

    [SetUp]
    public void SetUp()
    {
        _chosen.Clear();
        _deleted.Clear();
        _focused.Clear();
        _menu = new ChosenCardCommands(() => _chosen, () => NoneReason, _commands, new Owner(),
            new Command(card => _focused.Add(card), card => card is WorkstreamCardViewModel), _deleted.Add);
    }

    [Test]
    public void WithNoCardSelected_EveryCommandIsOff_AndSaysSo()
    {
        Assert.Multiple(() =>
        {
            foreach (ReasonedCommand command in AllCommands())
            {
                Assert.That(command.CanExecute(null), Is.False);
                Assert.That(command.WhyNot, Is.EqualTo(NoneReason));
            }
        });
    }

    [Test]
    public void WithTwoCardsSelected_TheySayToSelectOne()
    {
        _chosen.AddRange([Card("a"), Card("b")]);

        Assert.Multiple(() =>
        {
            Assert.That(_menu.Resume.CanExecute(null), Is.False);
            Assert.That(_menu.Resume.WhyNot, Is.EqualTo("2 workstreams are selected: select one"));
        });
    }

    [Test]
    public void WithOneCard_ACommandRunsThatCardsOwn()
    {
        bool resumed = false;
        WorkstreamCardViewModel card = Card("a");
        card.ResumeCommand = new Command(_ => resumed = true);
        _chosen.Add(card);

        Assert.That(_menu.Resume.CanExecute(null), Is.True);
        _menu.Resume.Execute(null);

        Assert.That(resumed, Is.True);
    }

    [Test]
    public void WhenTheCardsOwnCommandCannotRun_ItIsOff_WithTheCardsReason()
    {
        WorkstreamCardViewModel card = Card("a");
        card.CloseNowCommand = new Command(_ => { }, _ => false);
        _chosen.Add(card);

        Assert.Multiple(() =>
        {
            Assert.That(_menu.ExitSession.CanExecute(null), Is.False);
            Assert.That(_menu.ExitSession.WhyNot, Is.EqualTo("a has no session waiting to exit"));
        });
    }

    [Test]
    public void ACardWithNoSuchCommand_IsOff_NotLiveAndDoingNothing()
    {
        _chosen.Add(Card("a"));

        Assert.That(_menu.ShowOutput.CanExecute(null), Is.False);
    }

    [Test]
    public void AddingToAProject_ACardAlreadyInOne_SaysSo()
    {
        _chosen.Add(new WorkstreamCardViewModel(ProjectCards.Card("a", project: "theseus")));

        Assert.Multiple(() =>
        {
            Assert.That(_menu.AddToProject.CanExecute(null), Is.False);
            Assert.That(_menu.AddToProject.WhyNot, Is.EqualTo("a is already in a project"));
            Assert.That(_menu.RemoveFromProject.CanExecute(null), Is.False);
        });
    }

    [Test]
    public void Focus_PassesTheCard_AndDelete_AsksAboutIt()
    {
        WorkstreamCardViewModel card = Card("a");
        _chosen.Add(card);

        _menu.Focus.Execute(null);
        _menu.Delete.Execute(null);

        Assert.Multiple(() =>
        {
            Assert.That(_focused, Is.EqualTo(new object[] { card }));
            Assert.That(_deleted, Is.EqualTo(new[] { card }));
        });
    }

    [Test]
    public void TheCard_FollowsTheSelection_WhenTheShellReasksItsCommands()
    {
        WorkstreamCardViewModel card = Card("a");
        List<string?> changes = [];
        _menu.PropertyChanged += (_, e) => changes.Add(e.PropertyName);

        _chosen.Add(card);
        _commands.RaiseAll();
        WorkstreamCardViewModel? chosen = _menu.Card;
        _chosen.Add(Card("b"));
        _commands.RaiseAll();

        Assert.Multiple(() =>
        {
            Assert.That(chosen, Is.SameAs(card));
            Assert.That(_menu.Card, Is.Null);
            Assert.That(changes, Is.EqualTo(new[] { nameof(ChosenCardCommands.Card), nameof(ChosenCardCommands.Card) }));
        });
    }

    private static WorkstreamCardViewModel Card(string key) => new(ProjectCards.Card(key));

    [Test]
    public void Pause_ActsOnEverySelectedCard_ThroughTheFirstCardsMenuPause()
    {
        WorkstreamCardViewModel first = Card("a");
        int paused = 0;
        first.MenuPauseCommand = new Command(_ => paused++);
        _chosen.AddRange([first, Card("b")]);

        Assert.That(_menu.Pause.CanExecute(null), Is.True, "several selected is fine: the card's own Pause acts on the selection");

        _menu.Pause.Execute(null);

        Assert.That(paused, Is.EqualTo(1));
    }

    private IEnumerable<ReasonedCommand> AllCommands() =>
    [
        _menu.Focus, _menu.Resume, _menu.StartFresh, _menu.ExitSession, _menu.ReopenTomorrow, _menu.RunInTab, _menu.RunHeadless,
        _menu.RunByDefault, _menu.ShowOutput, _menu.OpenInTab, _menu.ResetBreaker, _menu.OneChosen, _menu.SpawnFollowOn,
        _menu.RenameHandoff, _menu.AddToProject, _menu.RemoveFromProject, _menu.ConvertToProject, _menu.Delete, _menu.Pause,
    ];

    private sealed class Owner : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged
        {
            add { }
            remove { }
        }
    }
}
