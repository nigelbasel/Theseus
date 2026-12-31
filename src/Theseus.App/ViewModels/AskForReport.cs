using Theseus.Model.Domain;
using Theseus.Model.Links;

namespace Theseus.App.ViewModels;

/// <summary>Has a card that ended without handing in its document write it: brought back to the board if need be, then told, or started with the ask.</summary>
public sealed class AskForReport(ShellViewModel shell)
{
    /// <summary>Asks for a link's document; why it could not be asked for, or null when it was.</summary>
    public string? Of(Link link)
    {
        ArgumentNullException.ThrowIfNull(link);

        BringBack(link.From);

        if (shell.Board.Card(link.From) is not { } card)
        {
            return $"{link.From} is not on the board, so nobody can be asked.";
        }

        string ask = $"The user asks for the document you ended without handing in: {link.Output}. Write it from what you did, then call report_back with it. Do nothing else.";

        if (shell.GiveNext(card, ask))
        {
            shell.Say($"{card.Title} is asked for its report with its next turn.");

            return null;
        }

        if (shell.StartWith(card, ask, "ReportAskedFor") is { } notStarted)
        {
            return notStarted;
        }

        shell.Say($"{card.Title} is started again, to write its report and hand it in.");

        return null;
    }

    private void BringBack(string key)
    {
        BoardViewModel board = shell.Board;

        if (board.Stored(key) is { IsArchived: true })
        {
            board.ShowArchived = false;
            board.Restore([key]);
        }

        if (board.Card(key) is { } done && string.Equals(done.Column, board.Stages.LastOrDefault(), StringComparison.OrdinalIgnoreCase))
        {
            board.Place(key, board.Stages.Contains(BoardSplit.InProgress) ? BoardSplit.InProgress : board.Stages.SkipLast(1).LastOrDefault(), done.Area);
        }
    }
}
