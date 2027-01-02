using System.ComponentModel;
using System.Windows.Input;

namespace Theseus.App.ViewModels;

/// <summary>
/// The View menu's and the toolbar's commands that act on what is shown: Fold all and Unfold all for the board's cards, the
/// open project's pieces of work or All projects' rows, and the side panels' folding and Add link. Each says why when it
/// cannot run.
/// </summary>
public sealed class ViewMenuCommands
{
    private readonly CommandSet _commands;
    private readonly INotifyPropertyChanged _owner;
    private readonly Func<bool> _onBoard;
    private readonly Func<ProjectViewModel?> _view;
    private readonly Func<KanbanViewModel?> _allProjects;

    /// <summary>Creates the commands.</summary>
    /// <param name="commands">The shell's commands, re-asked whenever what is shown moves.</param>
    /// <param name="owner">The shell.</param>
    /// <param name="onBoard">Whether the board fills the main area.</param>
    /// <param name="board">The board's Fold all, Unfold all and Fold cards with no session.</param>
    /// <param name="view">The open project's view, or null on the board and on All projects.</param>
    /// <param name="allProjects">All projects, or null while it is not shown.</param>
    /// <param name="chains">The Chains panel, or null.</param>
    /// <param name="locks">The Locks panel, or null.</param>
    public ViewMenuCommands(CommandSet commands, INotifyPropertyChanged owner, Func<bool> onBoard, (ICommand Fold, ICommand Unfold, ICommand FoldIdle) board,
        Func<ProjectViewModel?> view, Func<KanbanViewModel?> allProjects, Func<ChainsViewModel?> chains, Func<LocksViewModel?> locks)
    {
        _commands = commands;
        _owner = owner;

        _onBoard = onBoard;
        _view = view;
        _allProjects = allProjects;
        FoldAll = Shown(board.Fold, project => project.CollapseAllCommand, rows => rows.FoldAllCommand, "No card is open to fold");
        UnfoldAll = Shown(board.Unfold, project => project.ExpandAllCommand, rows => rows.UnfoldAllCommand, "No card is folded");
        FoldIdle = For(() => onBoard() ? board.FoldIdle : null, () => onBoard()
            ? (board.FoldIdle as ReasonedCommand)?.WhyNot ?? "No card without a session is open to fold"
            : "Only the board's cards are folded this way: open the board");
        ResetColumns = For(() => allProjects()?.ResetColumnsCommand, "Only All projects has columns to reset: open All projects");
        FoldChains = For(() => chains()?.FoldAllCommand, "There are no chains to fold");
        UnfoldChains = For(() => chains()?.UnfoldAllCommand, "There are no chains to unfold");
        FoldLocks = For(() => locks()?.CollapseAllCommand, "No lock is open to fold");
        UnfoldLocks = For(() => locks()?.ExpandAllCommand, "No lock is folded");
        AddLink = For(() => chains()?.BeginAddLinkCommand, "Show a card's chain in the Chains panel first",
            () => chains()?.ShowChainsTabCommand.Execute(null));
    }

    /// <summary>Fold all: the board's cards, the open project's pieces of work, or All projects' rows.</summary>
    public ReasonedCommand FoldAll { get; }

    /// <summary>Unfold all: the board's cards, the open project's pieces of work, or All projects' rows.</summary>
    public ReasonedCommand UnfoldAll { get; }

    /// <summary>Fold cards with no session, on the board.</summary>
    public ReasonedCommand FoldIdle { get; }

    /// <summary>Reset columns, on All projects.</summary>
    public ReasonedCommand ResetColumns { get; }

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

    private ReasonedCommand Shown(ICommand board, Func<ProjectViewModel, ICommand> project, Func<KanbanViewModel, ICommand> allProjects, string boardReason) =>
        For(() => _onBoard() ? board : _view() is { } view ? (view.IsShowingWork ? project(view) : null) : _allProjects() is { } rows ? allProjects(rows) : null,
            () => _onBoard() ? (board as ReasonedCommand)?.WhyNot ?? boardReason : "Nothing is there to fold or unfold");

    private ReasonedCommand For(Func<ICommand?> command, string why, Action? first = null) => For(command, () => why, first);

    private ReasonedCommand For(Func<ICommand?> command, Func<string> why, Action? first = null) =>
        _commands.Track(new ReasonedCommand(_ =>
            {
                if (command() is { } run && run.CanExecute(null))
                {
                    first?.Invoke();
                    run.Execute(null);
                }
            },
            _ => command() is { } run && run.CanExecute(null) ? null : why(), _owner));
}
