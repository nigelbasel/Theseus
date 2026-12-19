namespace Theseus.App.ViewModels;

/// <summary>Goes to a card where it is drawn, selected and in sight: its box in its project's view, opened first, or its card on the board.</summary>
/// <param name="shell">The window the card is shown in.</param>
internal sealed class CardJump(ShellViewModel shell)
{
    /// <summary>Goes to a card, lifting whatever filter hides it.</summary>
    public void To(string key)
    {
        string? project = shell.ProjectOf(key);

        if (project is not null && shell.ProjectReadingOf(project) is { IsReadable: true })
        {
            ToBox(key, project);
        }
        else
        {
            ToCardOnBoard(key);
        }
    }

    private void ToBox(string key, string project)
    {
        if (!IsOpen(project))
        {
            shell.OpenProject(project);
        }

        if (shell.ProjectView is not { } view || !IsOpen(project) || BoxOf(key, view) is not { } box)
        {
            OpenProperties(key, project);

            return;
        }

        if (!box.IsShown && view.HiddenText.Length > 0)
        {
            shell.Board.ShowsActiveOnly = false;
            shell.Board.Search.Clear();
        }

        view.GoToCard(box.Piece.CardKey);
    }

    // While the board shows its archive a step's box does not know its check cards, so the step they check is looked for.
    private PieceNodeViewModel? BoxOf(string key, ProjectViewModel view) =>
        view.BoxOf(key) ?? (shell.Board.Stored(key)?.ChecksFor is { } step ? view.BoxOf(step) : null);

    private void OpenProperties(string key, string project)
    {
        if (shell.Board.Card(key)?.PropertiesCommand is { } properties)
        {
            properties.Execute(null);
        }
        else
        {
            shell.Warn($"{shell.Board.Stored(key)?.Title ?? key} has no box in {project}.");
        }
    }

    // The archive is a saved setting that stops steps hearing their checks' results, so it changes only where it is seen to.
    private void ToCardOnBoard(string key)
    {
        if (shell.Board.Stored(key) is not { } stored)
        {
            shell.Warn($"{key} is no longer on the board.");

            return;
        }

        if (shell.IsProjectViewShown)
        {
            shell.CloseProject();
        }

        shell.Board.ShowArchived = stored.IsArchived;

        if (shell.Board.Card(key) is { } card)
        {
            shell.Board.Select(card);
            shell.Board.ClickSelect(card, toggle: false, extend: false);
            shell.Reveal(card);
        }
    }

    private bool IsOpen(string project) => string.Equals(shell.ProjectView?.Name, project, StringComparison.OrdinalIgnoreCase);
}
