using Theseus.Model.Domain;

namespace Theseus.App.ViewModels;

/// <summary>Makes a card for a press: its plan is written in the background, and the card is handed on once it is on the board.</summary>
/// <param name="board">The board the card goes on, and its plans.</param>
/// <param name="presses">Does the writing once, however often it is pressed.</param>
/// <param name="takenKeys">Keys no plan has that a new card may not take either.</param>
/// <param name="warn">Says why a card was not made.</param>
public sealed class NewCards(BoardViewModel board, PressesOnce presses, Func<IReadOnlyCollection<string>> takenKeys, Action<string> warn)
{
    /// <summary>
    /// Writes <paramref name="plan"/> under a key of its own, after <paramref name="first"/>, gives the key to
    /// <paramref name="written"/> while still in the background, and gives its card to <paramref name="made"/>.
    /// </summary>
    public Task Make(string press, SessionPlan plan, Action<WorkstreamCardViewModel> made, Action? first = null, Action<string>? written = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(made);

        IReadOnlyCollection<string> taken = takenKeys();

        return presses.Run(press, $"Making {plan.Title}…", () =>
        {
            first?.Invoke();
            string key = board.Plans.AddNew(plan with { Order = board.Plans.NextOrder() }, taken);
            written?.Invoke(key);

            return () => Show(key, plan.Title, made);
        }, why => warn($"{plan.Title} was not made: {why}"));
    }

    private void Show(string key, string title, Action<WorkstreamCardViewModel> made)
    {
        board.ShowWritten(key);

        if (board.Card(key) is not { } card)
        {
            warn($"{title} was written but is not on the board; refresh and try again.");

            return;
        }

        made(card);
    }
}
