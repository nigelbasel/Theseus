using System.Windows.Input;
using Theseus.Model.Launching;
using Theseus.Model.Projects;

namespace Theseus.App.ViewModels;

/// <summary>
/// What a project view offers for a piece of work's card, its box's right-click menu, and the toolbar's Start, Stop, Pause and
/// Archive card and Focus session, which act on the ticked cards on the board and on the selected piece's card in a project.
/// </summary>
public sealed class PieceCardActions
{
    // What the menu's own items already say, under the box's labels for them.
    private static readonly string[] SaidByTheMenu = ["Start", ActionGlyph.Name(WhoStarts.StartAnywayLabel), "Stop", "Properties"];

    private static readonly string[] OffTheBoard = ["Properties", "Start", "Resume the last conversation", "Stop", "Pause", "Exit session"];

    private readonly ShellViewModel _shell;
    private readonly Func<IReadOnlyList<WorkstreamCardViewModel>> _chosen;
    private readonly Func<string?> _cannotLaunch;

    /// <summary>Creates the actions.</summary>
    /// <param name="shell">The shell whose commands they run.</param>
    /// <param name="chosen">The card of the piece selected just now, or none.</param>
    /// <param name="commands">The shell's commands, re-asked whenever the selection moves.</param>
    /// <param name="startAlone">Starts a card and no other, its project being stopped or not.</param>
    /// <param name="cannotLaunch">Why Theseus can start no session, or null when it can.</param>
    public PieceCardActions(ShellViewModel shell, Func<IReadOnlyList<WorkstreamCardViewModel>> chosen, CommandSet commands,
        Action<WorkstreamCardViewModel> startAlone, Func<string?> cannotLaunch)
    {
        ArgumentNullException.ThrowIfNull(commands);

        _shell = shell;
        _chosen = chosen;
        _cannotLaunch = cannotLaunch;
        StartAlone = commands.Track(new Command(asked => startAlone((WorkstreamCardViewModel)asked!), shell.StartCardCommand.CanExecute, shell));
        Start = commands.Track(OnTheSelected(shell.StartSelectedCommand, StartAlone, WhyNoStart));
        Stop = commands.Track(OnTheSelected(shell.StopSelectedCommand, shell.StopCardCommand, WhyNoStop));
        Pause = commands.Track(OnWhatIsShown(shell.ChosenCard.Pause));
        Archive = commands.Track(OnWhatIsShown(shell.ArchiveSelectedCommand, card => card.IsLive ? $"{card.Title} has a session running: stop it first" : null));
        Focus = commands.Track(OnWhatIsShown(shell.ChosenCard.Focus));
    }

    /// <summary>
    /// Starts the card given and no other. The board's Start runs a stopped project again; here the project has a Start of its own.
    /// </summary>
    public Command StartAlone { get; }

    /// <summary>Start card: the ticked cards, or the selected piece's card.</summary>
    public ReasonedCommand Start { get; }

    /// <summary>Stop card: the ticked cards, or the selected piece's card.</summary>
    public ReasonedCommand Stop { get; }

    /// <summary>Pause card: the ticked cards, or the selected piece's card.</summary>
    public ReasonedCommand Pause { get; }

    /// <summary>Archive card: the ticked cards, or the selected piece's card.</summary>
    public ReasonedCommand Archive { get; }

    /// <summary>Focus session: the ticked card's terminal, or the selected piece's card's.</summary>
    public ReasonedCommand Focus { get; }

    /// <summary>
    /// The right-click menu of a piece's box: the main board's card menu, each item greyed with its reason when it does not
    /// apply, then what its box offers besides. Asked for as the menu opens, so it says what is so then.
    /// </summary>
    /// <param name="piece">The piece of work.</param>
    /// <param name="onItsBox">The actions its box offers.</param>
    public IReadOnlyList<PieceActionViewModel> Menu(PieceOfWork piece, IReadOnlyList<PieceActionViewModel> onItsBox)
    {
        ArgumentNullException.ThrowIfNull(piece);
        ArgumentNullException.ThrowIfNull(onItsBox);

        IEnumerable<PieceActionViewModel> besides = onItsBox.Where(action => !SaidByTheMenu.Contains(action.SpokenLabel)).Select(WithItsReason);

        return _shell.Board.Card(piece.CardKey) is { } card ? [.. OfTheCard(card), .. besides]
            : WhyOffTheBoard(piece) is { } why ? [.. OffTheBoard.Select(label => Off(label, why)), .. besides]
            : [.. onItsBox.Select(WithItsReason)];
    }

    private IEnumerable<PieceActionViewModel> OfTheCard(WorkstreamCardViewModel card)
    {
        CardReasons why = new CardReasons(card, _cannotLaunch());

        yield return new PieceActionViewModel("Properties", () => card.PropertiesCommand?.Execute(null),
            toolTip: $"Open {card.Title}'s details here, at Overview", isDefault: true);
        yield return Item("Start", StartAlone, card, $"Start {card.Title}", why.Start);
        yield return Item("Resume the last conversation", card.ResumeCommand, card, card.ResumeTooltip, why.Resume);
        yield return Item("Start fresh from the handoff", card.StartFreshCommand, card, StartModeChoice.FreshTooltip, why.Start);
        yield return Item("Stop", _shell.StopCardCommand, card, $"Ask {card.Title} to write its handover and stop", why.Stop);
        yield return Item(card.IsPaused ? "Unpause" : "Pause", card.MenuPauseCommand, card, card.PauseTooltip, why.Other);
        yield return Item("Exit session", card.CloseNowCommand, card,
            "Type /exit into this session once more. Brings its terminal to the front.", why.ExitSession);
        yield return Item(card.IsBlocked ? "Unblock" : "Block", card.ToggleBlockedCommand, card, card.IsBlocked
            ? "Take the blocked mark off. The card keeps its stage."
            : "Blocked means waiting on something outside your control. The card keeps its stage.", why.Other);
        yield return Item("Duties…", card.DutiesCommand, card,
            "The instructions Theseus gives this card on a cadence: run, pause, change or add them.", why.Other);
        yield return Item("Spawn follow-on…", card.SpawnFollowOnCommand, card,
            "Create a new card this one hands over to, in the same working directory.", why.SpawnFollowOn);
        yield return Item("Rename handover to match title", card.RenameHandoffCommand, card, card.HandoffRenameToolTip, why.RenameHandoff);
    }

    private string WhyNoStart(WorkstreamCardViewModel card) => new CardReasons(card, _cannotLaunch()).Start;

    private string WhyNoStop(WorkstreamCardViewModel card) => new CardReasons(card).Stop;

    private ReasonedCommand OnTheSelected(ReasonedCommand onTheBoard, Command command, Func<WorkstreamCardViewModel, string> why) => new(
        _ =>
        {
            if (_shell.IsBoardShown)
            {
                onTheBoard.Execute(null);
            }
            else if (_chosen() is [var card])
            {
                command.Execute(card);
            }
        },
        _ => _shell.IsBoardShown ? WhyNot(onTheBoard)
            : _chosen() is not [var card] ? WhyNoneIsChosen()
            : command.CanExecute(card) ? null : why(card), _shell);

    // For a command that already acts on the piece selected in a project: only its reason differs there.
    private ReasonedCommand OnWhatIsShown(ReasonedCommand command, Func<WorkstreamCardViewModel, string?>? why = null) => new(
        _ => command.Execute(null),
        _ => _shell.IsBoardShown ? WhyNot(command)
            : _chosen() is not [var card] ? WhyNoneIsChosen()
            : command.CanExecute(null) ? null : why?.Invoke(card) ?? command.WhyNot, _shell);

    private static string? WhyNot(ReasonedCommand command) => command.CanExecute(null) ? null : command.WhyNot;

    private string WhyNoneIsChosen() =>
        _shell.ProjectView is not { } view ? "Open a project's tab to act on a card in it"
        : (view.SelectedPiece is { } piece ? WhyOffTheBoard(piece) : null) ?? "Select a piece of work that has a workstream";

    // The board holds its archived cards or the others, as View > Show archived cards says, and a project's boxes are of both.
    private string? WhyOffTheBoard(PieceOfWork piece) => _shell.Board.Stored(piece.CardKey) is not { } stored ? null
        : stored.IsArchived ? $"{stored.Title} is archived: restore it first"
        : $"The board is showing archived cards: turn off View > Show archived cards to act on {stored.Title}";

    private static PieceActionViewModel Off(string label, string why) => new(label, () => { }, isEnabled: false, why) { Note = why };

    private static PieceActionViewModel Item(string label, ICommand? command, WorkstreamCardViewModel card, string toolTip, string why)
    {
        string? whyNot = command?.CanExecute(card) == true ? null : why;

        return new PieceActionViewModel(label, () => command?.Execute(card), whyNot is null, whyNot ?? toolTip) { Note = whyNot };
    }

    // A disabled action's tooltip is its reason; a menu shows that in plain view.
    private static PieceActionViewModel WithItsReason(PieceActionViewModel action) => action.IsEnabled || action.Note is not null
        ? action
        : Off(action.Label, action.ToolTip ?? string.Empty);
}
