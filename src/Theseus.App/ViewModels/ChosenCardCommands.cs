using System.ComponentModel;
using System.Windows.Input;
using Theseus.Model.Domain;

namespace Theseus.App.ViewModels;

/// <summary>
/// The Workstream menu's commands for one workstream: the card ticked on the board, or the card of the piece selected
/// in a project. Each runs that card's own command, as its right-click menu does, and says why when it cannot.
/// </summary>
public sealed class ChosenCardCommands : INotifyPropertyChanged
{
    private readonly Func<IReadOnlyList<WorkstreamCardViewModel>> _chosen;
    private readonly Func<string> _whyNone;
    private readonly CommandSet _commands;
    private readonly INotifyPropertyChanged _owner;
    private readonly Command _follow;
    private WorkstreamCardViewModel? _card;

    /// <summary>Creates the commands.</summary>
    /// <param name="chosen">The cards selected just now.</param>
    /// <param name="whyNone">What a command says when no card is selected.</param>
    /// <param name="commands">The shell's commands, re-asked whenever the selection moves.</param>
    /// <param name="owner">The shell.</param>
    /// <param name="focus">The shell's Focus, which takes the card.</param>
    /// <param name="delete">Opens a card's properties and asks there whether to delete it.</param>
    public ChosenCardCommands(Func<IReadOnlyList<WorkstreamCardViewModel>> chosen, Func<string> whyNone, CommandSet commands,
        INotifyPropertyChanged owner, ICommand focus, Action<WorkstreamCardViewModel> delete)
    {
        ArgumentNullException.ThrowIfNull(commands);

        _chosen = chosen;
        _whyNone = whyNone;
        _commands = commands;
        _owner = owner;

        // Re-asked with the rest of the shell's commands, so Card follows the selection without the shell telling it.
        _follow = commands.Track(new Command(_ => { }, _ => true, owner));
        _follow.CanExecuteChanged += (_, _) => Card = One();

        Focus = Run(card => focus.Execute(card), card => focus.CanExecute(card) ? null : $"{card.Title} has no session open");
        Resume = For(card => card.ResumeCommand, card => card.IsLive ? $"{card.Title} is running" : card.ResumeTooltip);
        StartFresh = For(card => card.StartFreshCommand, card => card.IsLive ? $"{card.Title} is running" : $"{card.Title} cannot start just now");
        ExitSession = For(card => card.CloseNowCommand, card => $"{card.Title} has no session waiting to exit");
        ReopenTomorrow = For(card => card.ToggleReopenTomorrowCommand, card => $"{card.Title} cannot be changed just now");
        RunInTab = For(card => card.RunInTabCommand, card => $"{card.Title} cannot be changed just now");
        RunHeadless = For(card => card.RunHeadlessCommand, card => $"{card.Title} cannot be changed just now");
        RunByDefault = For(card => card.RunByDefaultCommand, card => $"{card.Title} cannot be changed just now");
        ShowOutput = For(card => card.ShowOutputCommand, card => $"{card.Title} has no headless run");
        OpenInTab = For(card => card.OpenInTabCommand, card => $"{card.Title} has no headless run");
        ResetBreaker = For(card => card.ResetBreakerCommand, card => $"{card.Title} was not paused after failing runs");
        OneChosen = Run(_ => { }, _ => null);
        SpawnFollowOn = For(card => card.SpawnFollowOnCommand, card => $"{card.Title} cannot hand over to a new card just now");
        RenameHandoff = For(card => card.RenameHandoffCommand, card => $"{card.Title}'s handover already matches its title");
        AddToProject = For(card => card.AddToProjectCommand, NotForAProject);
        RemoveFromProject = For(card => card.RemoveFromProjectCommand,
            card => card.Workstream.Project is null ? $"{card.Title} is in no project" : $"{card.Title} is its project's own card");
        ConvertToProject = For(card => card.ConvertToProjectCommand, NotForAProject);
        Delete = Run(delete, card => card.IsLive ? $"{card.Title} is running: stop it first" : null);
        Pause = _commands.Track(new ReasonedCommand(_ => _chosen().FirstOrDefault()?.MenuPauseCommand?.Execute(null),
            _ => _chosen() is [] ? _whyNone() : null, _owner));
    }

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>The one card the commands act on, or null when none, or more than one, is selected.</summary>
    public WorkstreamCardViewModel? Card
    {
        get => _card;
        private set
        {
            if (!ReferenceEquals(_card, value))
            {
                _card = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Card)));
            }
        }
    }

    /// <summary>Focus session: its terminal tab to the front.</summary>
    public ReasonedCommand Focus { get; }

    /// <summary>Resume the last conversation.</summary>
    public ReasonedCommand Resume { get; }

    /// <summary>Start fresh from the handoff.</summary>
    public ReasonedCommand StartFresh { get; }

    /// <summary>Exit session.</summary>
    public ReasonedCommand ExitSession { get; }

    /// <summary>Reopen tomorrow, on and off.</summary>
    public ReasonedCommand ReopenTomorrow { get; }

    /// <summary>Run in a tab.</summary>
    public ReasonedCommand RunInTab { get; }

    /// <summary>Run headless.</summary>
    public ReasonedCommand RunHeadless { get; }

    /// <summary>Run as the project says.</summary>
    public ReasonedCommand RunByDefault { get; }

    /// <summary>Its headless run's output.</summary>
    public ReasonedCommand ShowOutput { get; }

    /// <summary>End its headless run and resume the conversation in a tab.</summary>
    public ReasonedCommand OpenInTab { get; }

    /// <summary>Resume after failing runs.</summary>
    public ReasonedCommand ResetBreaker { get; }

    /// <summary>A submenu's own command, Headless or Tags: on while one card is selected.</summary>
    public ReasonedCommand OneChosen { get; }

    /// <summary>Spawn follow-on.</summary>
    public ReasonedCommand SpawnFollowOn { get; }

    /// <summary>Rename the handover to match the title.</summary>
    public ReasonedCommand RenameHandoff { get; }

    /// <summary>Add to project.</summary>
    public ReasonedCommand AddToProject { get; }

    /// <summary>Remove from project.</summary>
    public ReasonedCommand RemoveFromProject { get; }

    /// <summary>Convert to project.</summary>
    public ReasonedCommand ConvertToProject { get; }

    /// <summary>Delete, asked in its properties.</summary>
    public ReasonedCommand Delete { get; }

    /// <summary>Pause the selected cards, stopping their sessions with a handoff; on a paused card, unpause.</summary>
    public ReasonedCommand Pause { get; }

    private static string NotForAProject(WorkstreamCardViewModel card) =>
        card.Workstream.Project is not null ? $"{card.Title} is already in a project"
        : card.Workstream.Role != WorkstreamRole.None ? $"{card.Title} is a project's own card"
        : "Needs a projects folder, set in Settings";

    private WorkstreamCardViewModel? One() => _chosen() is [var only] ? only : null;

    private string? WhyNoOne() => _chosen() switch
    {
        [] => _whyNone(),
        [_] => null,
        var many => $"{many.Count} workstreams are selected: select one",
    };

    private ReasonedCommand For(Func<WorkstreamCardViewModel, ICommand?> command, Func<WorkstreamCardViewModel, string> why) =>
        Run(card =>
            {
                if (command(card) is { } run && run.CanExecute(null))
                {
                    run.Execute(null);
                }
            },
            card => command(card) is { } run && run.CanExecute(null) ? null : why(card));

    private ReasonedCommand Run(Action<WorkstreamCardViewModel> execute, Func<WorkstreamCardViewModel, string?> whyNot) =>
        _commands.Track(new ReasonedCommand(_ =>
            {
                if (One() is { } card && whyNot(card) is null)
                {
                    execute(card);
                }
            },
            _ => WhyNoOne() ?? whyNot(One()!), _owner));
}
