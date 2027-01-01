using System.ComponentModel;
using System.Windows.Input;

namespace Theseus.App.ViewModels;

/// <summary>
/// The Project menu's commands. Start, Stop, Close, Archive, Properties and Focus lead act on the open project, and What
/// needs attention, Rename objective and the overview's on its view; the rest act on the open project or, with none open,
/// the one project ticked. Each runs the project's own command, and says why when it cannot.
/// </summary>
public sealed class ProjectMenuCommands : INotifyPropertyChanged
{
    private readonly Func<ProjectCardViewModel?> _open;
    private readonly Func<string?> _whyNotOpen;
    private readonly Func<IReadOnlyList<ProjectCardViewModel>> _chosen;
    private readonly Func<ProjectViewModel?> _view;
    private readonly CommandSet _commands;
    private readonly INotifyPropertyChanged _owner;
    private readonly Command _follow;
    private ProjectCardViewModel? _project;

    /// <summary>Creates the commands.</summary>
    /// <param name="open">The open project's card, or null.</param>
    /// <param name="whyNotOpen">Why no project's tab is shown, or null when one is.</param>
    /// <param name="chosen">The project cards ticked on the board or on All projects.</param>
    /// <param name="view">The open project's view, or null.</param>
    /// <param name="commands">The shell's commands, re-asked whenever what is shown or ticked moves.</param>
    /// <param name="owner">The shell.</param>
    /// <param name="whyNoStart">Why the open project cannot start.</param>
    public ProjectMenuCommands(Func<ProjectCardViewModel?> open, Func<string?> whyNotOpen, Func<IReadOnlyList<ProjectCardViewModel>> chosen,
        Func<ProjectViewModel?> view, CommandSet commands, INotifyPropertyChanged owner, Func<ProjectCardViewModel, string> whyNoStart)
    {
        ArgumentNullException.ThrowIfNull(commands);

        _open = open;
        _whyNotOpen = whyNotOpen;
        _chosen = chosen;
        _view = view;
        _commands = commands;
        _owner = owner;

        // Re-asked with the rest of the shell's commands, so Project follows what is shown and ticked.
        _follow = commands.Track(new Command(_ => { }, _ => true, owner));
        _follow.CanExecuteChanged += (_, _) => Project = Target();

        Start = ForOpen(card => card.StartCommand, whyNoStart);
        Stop = ForOpen(card => card.StopCommand, card => $"Nothing of {card.Title} is running, no duty of it is live and its cards hold no lock");
        Close = ForOpen(card => card.CloseCommand, card => $"{card.Title} cannot be closed just now");
        Archive = ForOpen(card => card.ArchiveCommand, card => $"{card.Title} cannot be archived just now");
        Properties = ForOpen(card => card.PropertiesCommand, card => $"{card.Title} has no properties to show");
        FocusLead = ForOpen(card => card.FocusLeadCommand, card => card.FocusLeadToolTip);
        Reopen = For(card => card.ReopenCommand, card => $"{card.Title} is not closed or archived");
        NotAProject = For(card => card.HideCommand, card => $"{card.Title}'s project.md reads: it is a project");
        OpenFile = For(card => card.OpenFileCommand, card => $"{card.Title} has no project.md to open");
        AddObjective = For(card => card.AddObjectiveCommand, card => $"{card.Title} cannot take an objective just now");
        OneChosen = Run(_ => null, _ => { });
        WhatNeedsAttention = ForView(view => view.IsShowingWork ? view.OpenWhatNeedsAttentionCommand : null, _ => "Measures shows no pieces of work: open Rounds and work or Objectives only");
        RenameObjective = ForView(view => view.SelectedObjective?.EditObjectiveCommand, _ => "Select an objective's heading in the project view");
        MakeOverview = ForView(view => view.MakeOverviewCommand, view => $"The overview of {view.Title} is being made");
        AskOverviewProse = ForView(view => view.AskOverviewProseCommand, view => $"{view.Title}'s lead cannot be asked just now");
    }

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>The project the commands that need not be open act on: the open one, or the one ticked, or null.</summary>
    public ProjectCardViewModel? Project
    {
        get => _project;
        private set
        {
            if (!ReferenceEquals(_project, value))
            {
                _project = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Project)));
            }
        }
    }

    /// <summary>Start the project.</summary>
    public ReasonedCommand Start { get; }

    /// <summary>Stop the project….</summary>
    public ReasonedCommand Stop { get; }

    /// <summary>Close project….</summary>
    public ReasonedCommand Close { get; }

    /// <summary>Archive project….</summary>
    public ReasonedCommand Archive { get; }

    /// <summary>Project properties.</summary>
    public ReasonedCommand Properties { get; }

    /// <summary>Focus lead session.</summary>
    public ReasonedCommand FocusLead { get; }

    /// <summary>Reopen project.</summary>
    public ReasonedCommand Reopen { get; }

    /// <summary>Not a project, for a card whose project.md does not read.</summary>
    public ReasonedCommand NotAProject { get; }

    /// <summary>Open project.md.</summary>
    public ReasonedCommand OpenFile { get; }

    /// <summary>Add objective….</summary>
    public ReasonedCommand AddObjective { get; }

    /// <summary>The Tags submenu's own command: on while there is one project to act on.</summary>
    public ReasonedCommand OneChosen { get; }

    /// <summary>What needs attention: opens what is busy, waiting or stuck in the open project, and folds the rest.</summary>
    public ReasonedCommand WhatNeedsAttention { get; }

    /// <summary>Rename objective…, for the objective selected in the open project.</summary>
    public ReasonedCommand RenameObjective { get; }

    /// <summary>Make the overview report.</summary>
    public ReasonedCommand MakeOverview { get; }

    /// <summary>Ask the lead to write the overview's prose.</summary>
    public ReasonedCommand AskOverviewProse { get; }

    private ProjectCardViewModel? Target() => _open() ?? (_chosen() is [var only] ? only : null);

    private ReasonedCommand ForOpen(Func<ProjectCardViewModel, ICommand?> command, Func<ProjectCardViewModel, string> why) =>
        _commands.Track(new ReasonedCommand(_ =>
            {
                if (_open() is { } card && command(card) is { } run && run.CanExecute(null))
                {
                    run.Execute(null);
                }
            },
            _ => _whyNotOpen()
                 ?? (_open() is not { } card ? "The project is not on the board"
                     : command(card) is { } run && run.CanExecute(null) ? null
                     : why(card)), _owner));

    private ReasonedCommand ForView(Func<ProjectViewModel, ICommand?> command, Func<ProjectViewModel, string> why) =>
        _commands.Track(new ReasonedCommand(_ =>
            {
                if (_view() is { } view && command(view) is { } run && run.CanExecute(null))
                {
                    run.Execute(null);
                }
            },
            _ => _whyNotOpen()
                 ?? (_view() is not { } view ? "The project's view is not open"
                     : command(view) is { } run && run.CanExecute(null) ? null
                     : why(view)), _owner));

    private ReasonedCommand For(Func<ProjectCardViewModel, ICommand?> command, Func<ProjectCardViewModel, string> why) =>
        Run(card => command(card) is { } run && run.CanExecute(null) ? null : why(card), card => command(card)?.Execute(null));

    private ReasonedCommand Run(Func<ProjectCardViewModel, string?> whyNot, Action<ProjectCardViewModel> execute) =>
        _commands.Track(new ReasonedCommand(_ =>
            {
                if (Target() is { } card && whyNot(card) is null)
                {
                    execute(card);
                }
            },
            _ => Target() is { } card ? whyNot(card)
                : _chosen().Count > 1 ? $"{_chosen().Count} projects are ticked: tick one, or open a project"
                : "Open a project, or tick one", _owner));
}
