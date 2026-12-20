namespace Theseus.App.ViewModels;

/// <summary>Find next, Find previous and opening the match, on the board or in the open project, whichever is shown.</summary>
/// <param name="board">The board.</param>
/// <param name="project">The open project's view, or null.</param>
/// <param name="isBoardShown">Whether the board is the view shown.</param>
/// <param name="stepOnBoard">Goes to the board's next match, or the one before.</param>
/// <param name="openOnBoard">Opens the board's current match.</param>
/// <param name="selected">The card of the piece selected in the project, or null when it has none on the board.</param>
/// <param name="open">Opens a card.</param>
public sealed class SearchSteps(BoardViewModel board, Func<ProjectViewModel?> project, Func<bool> isBoardShown, Action<bool> stepOnBoard,
    Action openOnBoard, Func<WorkstreamCardViewModel?> selected, Action<WorkstreamCardViewModel> open)
{
    /// <summary>Whether there is a search to step through.</summary>
    public bool CanStep => board.Search.IsOn && (isBoardShown() || project() is not null);

    /// <summary>Whether a match is selected to open.</summary>
    public bool CanOpen => project() is { } view ? board.Search.IsOn && view.IsOnASearchHit && selected() is not null : isBoardShown() && board.CurrentMatch is not null;

    /// <summary>Goes to the next match, or the one before.</summary>
    public void Step(bool forward)
    {
        if (project() is { } view)
        {
            view.StepSearch(forward);
        }
        else
        {
            stepOnBoard(forward);
        }
    }

    /// <summary>Opens the match selected.</summary>
    public void Open()
    {
        if (project() is null)
        {
            openOnBoard();
        }
        else if (selected() is { } card)
        {
            open(card);
        }
    }
}
