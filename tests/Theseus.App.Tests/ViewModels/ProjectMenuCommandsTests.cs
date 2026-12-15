using System.ComponentModel;
using Theseus.App.ViewModels;
using Theseus.ViewModels.Primitives;

namespace Theseus.Tests.ViewModels;

/// <summary>
/// The Project menu: Start, Stop, Close, Archive, Properties and Focus lead act on the open project; Reopen, Not a project,
/// Open project.md, Add objective and Tags act on the open project or, with none open, the one project ticked. Each runs
/// the project card's own command and is greyed with its reason when it cannot.
/// </summary>
[TestFixture]
public class ProjectMenuCommandsTests
{
    private const string NotOpen = "Open a project's tab to act on it";

    private readonly List<ProjectCardViewModel> _chosen = [];
    private readonly CommandSet _commands = new();
    private ProjectCardViewModel? _open;
    private ProjectMenuCommands _menu = null!;

    [SetUp]
    public void SetUp()
    {
        _chosen.Clear();
        _open = null;
        _menu = new ProjectMenuCommands(() => _open, () => _open is null ? NotOpen : null, () => _chosen, () => null, _commands, new Owner(),
            card => $"{card.Title} cannot start");
    }

    [Test]
    public void WithNoProjectOpen_TheOpenProjectsCommandsSaySo_EvenWithOneTicked()
    {
        _chosen.Add(Project("bym"));

        Assert.Multiple(() =>
        {
            Assert.That(_menu.Start.CanExecute(null), Is.False);
            Assert.That(_menu.Start.WhyNot, Is.EqualTo(NotOpen));
            Assert.That(_menu.WhatNeedsAttention.CanExecute(null), Is.False);
            Assert.That(_menu.WhatNeedsAttention.WhyNot, Is.EqualTo(NotOpen));
        });
    }

    [Test]
    public void WithAProjectOpen_StartRunsItsOwnCommand_OrGivesItsReason()
    {
        bool started = false;
        _open = Project("bym");
        _open.StartCommand = new Command(_ => started = true);

        _menu.Start.Execute(null);
        _open.StartCommand = new Command(_ => { }, _ => false);

        Assert.Multiple(() =>
        {
            Assert.That(started, Is.True);
            Assert.That(_menu.Start.CanExecute(null), Is.False);
            Assert.That(_menu.Start.WhyNot, Is.EqualTo("BYM cannot start"));
        });
    }

    [Test]
    public void Reopen_ActsOnTheOneProjectTicked_WhenNoneIsOpen()
    {
        bool reopened = false;
        ProjectCardViewModel closed = Project("bym");
        closed.ReopenCommand = new Command(_ => reopened = true);
        _chosen.Add(closed);

        Assert.That(_menu.Reopen.CanExecute(null), Is.True);
        _menu.Reopen.Execute(null);

        Assert.That(reopened, Is.True);
    }

    [Test]
    public void WithNoProjectToActOn_TheOthersSaySo()
    {
        _chosen.AddRange([Project("bym"), Project("theseus")]);

        Assert.Multiple(() =>
        {
            Assert.That(_menu.OpenFile.CanExecute(null), Is.False);
            Assert.That(_menu.OpenFile.WhyNot, Is.EqualTo("2 projects are ticked: tick one, or open a project"));
            _chosen.Clear();
            Assert.That(_menu.AddObjective.CanExecute(null), Is.False);
            Assert.That(_menu.AddObjective.WhyNot, Is.EqualTo("Open a project, or tick one"));
        });
    }

    [Test]
    public void ACommandTheProjectCannotRun_GivesItsReason()
    {
        _open = Project("bym");

        Assert.Multiple(() =>
        {
            Assert.That(_menu.NotAProject.CanExecute(null), Is.False);
            Assert.That(_menu.NotAProject.WhyNot, Is.EqualTo("BYM's project.md reads: it is a project"));
        });
    }

    [Test]
    public void TheProject_FollowsWhatIsOpenAndTicked_WhenTheShellReasksItsCommands()
    {
        ProjectCardViewModel ticked = Project("theseus");
        _chosen.Add(ticked);
        _commands.RaiseAll();
        ProjectCardViewModel? first = _menu.Project;
        _open = Project("bym");
        _commands.RaiseAll();

        Assert.Multiple(() =>
        {
            Assert.That(first, Is.SameAs(ticked));
            Assert.That(_menu.Project, Is.SameAs(_open));
        });
    }

    private static ProjectCardViewModel Project(string name) => new(name, name.ToUpperInvariant());

    private sealed class Owner : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged
        {
            add { }
            remove { }
        }
    }
}
