namespace Theseus.App.ViewModels;

/// <summary>Goes to a card where it is drawn, selected and in sight: its box in its project's view, opened first, or its card on the board.</summary>
/// <param name="shell">The window the card is shown in.</param>
internal sealed class CardJump(ShellViewModel shell)
{
    /// <summary>Goes to a card, lifting whatever filter hides it.</summary>
    public void To(string key)
    {
        if (shell.Board.Stored(key) is { } stored && stored.IsArchived != shell.Board.ShowArchived)
        {
            shell.Board.ShowArchived = stored.IsArchived;
        }

        if (shell.Board.Card(key) is not { } card)
        {
            shell.Warn($"{key} is no longer on the board.");
        }
        else if (card.Workstream.Project is { } project && shell.ProjectReadingOf(project) is { IsReadable: true })
        {
            ToBox(card, project);
        }
        else
        {
            ToCardOnBoard(card);
        }
    }

    private void ToBox(WorkstreamCardViewModel card, string project)
    {
        if (!IsOpen(project))
        {
            shell.OpenProject(project);
        }

        if (!IsOpen(project) || shell.ProjectView!.BoxOf(card.Key) is not { } box)
        {
            card.PropertiesCommand?.Execute(null);

            return;
        }

        if (!box.IsShown && shell.ProjectView.HiddenText.Length > 0)
        {
            shell.Board.ShowsActiveOnly = false;
            shell.Board.Search.Clear();
        }

        shell.ProjectView.GoToCard(card.Key);
    }

    private void ToCardOnBoard(WorkstreamCardViewModel card)
    {
        if (shell.IsProjectViewShown)
        {
            shell.CloseProject();
        }

        shell.Board.Select(card);
        shell.Board.ClickSelect(card, toggle: false, extend: false);
        shell.Reveal(card);
    }

    private bool IsOpen(string project) => string.Equals(shell.ProjectView?.Name, project, StringComparison.OrdinalIgnoreCase);
}
