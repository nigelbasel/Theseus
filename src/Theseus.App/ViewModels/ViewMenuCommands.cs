using System.ComponentModel;
using System.Windows.Input;

namespace Theseus.App.ViewModels;

/// <summary>
/// The View menu's commands that act on what is shown: Fold all and Unfold all for the board's cards or the open
/// project's pieces of work, and the side panels' folding and Add link. Each says why when it cannot run.
/// </summary>
public sealed class ViewMenuCommands
{
    private readonly CommandSet _commands;
    private readonly INotifyPropertyChanged _owner;
    private readonly Func<bool> _onBoard;
    private readonly Func<ProjectViewModel?> _view;

    /// <summary>Creates the commands.</summary>
    /// <param name="commands">The shell's commands, re-asked whenever what is shown moves.</param>
    /// <param name="owner">The shell.</param>
    /// <param name="onBoard">Whether the board fills the main area.</param>
    /// <param name="board">The board's Fold all and Unfold all.</param>
    /// <param name="view">The open project's view, or null on the board and on All projects.</param>
    /// <param name="chains">The Chains panel, or null.</param>
    /// <param name="locks">The Locks panel, or null.</param>
    public ViewMenuCommands(CommandSet commands, INotifyPropertyChanged owner, Func<bool> onBoard, (ICommand Fold, ICommand Unfold) board,
        Func<ProjectViewModel?> view, Func<ChainsViewModel?> chains, Func<LocksViewModel?> locks)
    {
        _commands = commands;
        _owner = owner;

        _onBoard = onBoard;
        _view = view;
        FoldAll = Shown(board.Fold, project => project.CollapseAllCommand, "No card is open to fold");
        UnfoldAll = Shown(board.Unfold, project => project.ExpandAllCommand, "No card is folded");
        FoldChains = For(() => chains()?.FoldAllCommand, "There are no chains to fold");
        UnfoldChains = For(() => chains()?.UnfoldAllCommand, "There are no chains to unfold");
        FoldLocks = For(() => locks()?.CollapseAllCommand, "No lock is open to fold");
        UnfoldLocks = For(() => locks()?.ExpandAllCommand, "No lock is folded");
        AddLink = For(() => chains()?.BeginAddLinkCommand, "Show a card's chain in the Chains panel first",
            () => chains()?.ShowChainsTabCommand.Execute(null));
    }

    /// <summary>Fold all: the board's cards, or the open project's pieces of work.</summary>
    public ReasonedCommand FoldAll { get; }

    /// <summary>Unfold all: the board's cards, or the open project's pieces of work.</summary>
    public ReasonedCommand UnfoldAll { get; }

    /// <summary>The Chains panel's Fold all.</summary>
    public ReasonedCommand FoldChains { get; }

    /// <summary>The Chains panel's Unfold all.</summary>
    public ReasonedCommand UnfoldChains { get; }

    /// <summary>The Locks panel's Fold all.</summary>
    public ReasonedCommand FoldLocks { get; }

    /// <summary>The Locks panel's Unfold all.</summary>
    public ReasonedCommand UnfoldLocks { get; }

    /// <summary>The Chains panel's Add link, showing the panel's Chains tab first.</summary>
    public ReasonedCommand AddLink { get; }

    private ReasonedCommand Shown(ICommand board, Func<ProjectViewModel, ICommand> project, string boardReason) =>
        _commands.Track(new ReasonedCommand(_ =>
            {
                if ((_onBoard() ? board : _view() is { } view ? project(view) : null) is { } run && run.CanExecute(null))
                {
                    run.Execute(null);
                }
            },
            _ => _onBoard() ? (board.CanExecute(null) ? null : (board as ReasonedCommand)?.WhyNot ?? boardReason)
                : _view() is not { } view ? "On All projects, use All projects layout"
                : project(view).CanExecute(null) ? null : "Nothing in the project is there to fold or unfold", _owner));

    private ReasonedCommand For(Func<ICommand?> command, string why, Action? first = null) =>
        _commands.Track(new ReasonedCommand(_ =>
            {
                if (command() is { } run && run.CanExecute(null))
                {
                    first?.Invoke();
                    run.Execute(null);
                }
            },
            _ => command() is { } run && run.CanExecute(null) ? null : why, _owner));
}
