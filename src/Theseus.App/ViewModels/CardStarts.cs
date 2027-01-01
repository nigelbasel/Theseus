using Theseus.App.Services;
using Theseus.Model.Launching;

namespace Theseus.App.ViewModels;

/// <summary>
/// Opens the cards one press starts, one after another. With <see cref="OffThread"/> set each tab's launch runs away from
/// the window's thread, the busy line names the card being started, and each card's start is applied here as it opens.
/// A card still waiting to open is not started a second time meanwhile.
/// </summary>
public sealed class CardStarts(BusyLineViewModel busy)
{
    private readonly HashSet<string> _starting = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Runs a launch away from the window's thread. Unset, every launch runs in place.</summary>
    public Func<BusyScope, Func<LaunchOutcome>, Task<LaunchOutcome>>? OffThread { get; set; }

    /// <summary>Told of a card whose start has begun or ended here.</summary>
    public Action<string>? Changed { get; set; }

    /// <summary>Told when applying what a start came to fails, and for which cards: the rest still open, and the press still ends.</summary>
    public Action<Exception, string>? Failed { get; set; }

    /// <summary>Whether a card waits to open.</summary>
    public bool IsStarting(string key) => _starting.Contains(key);

    /// <summary>
    /// Opens <paramref name="asked"/> in order, telling <paramref name="started"/> how each went and then
    /// <paramref name="finished"/>, as each opens.
    /// <paramref name="said"/> hears of a card left out because it is still waiting to open from an earlier start.
    /// </summary>
    public void Run(IReadOnlyList<CardStart> asked, Action<string> said, Action<CardStart, LaunchOutcome> started, Action finished)
    {
        ArgumentNullException.ThrowIfNull(asked);
        ArgumentNullException.ThrowIfNull(said);

        List<CardStart> starts = [.. asked.Where(start => !_starting.Contains(start.Workstream.Key))];

        foreach (CardStart waiting in asked.Except(starts))
        {
            said($"{waiting.Workstream.Title} is already starting.");
        }

        if (starts.Count == 0 || OffThread is not { } off)
        {
            foreach (CardStart start in starts)
            {
                started(start, Opened(start));
            }

            finished();

            return;
        }

        _ = OneAfterAnother(starts, off, started, finished);
    }

    private async Task OneAfterAnother(IReadOnlyList<CardStart> starts, Func<BusyScope, Func<LaunchOutcome>, Task<LaunchOutcome>> off,
        Action<CardStart, LaunchOutcome> started, Action finished)
    {
        using BusyScope scope = busy.Begin(Saying(starts, 0));
        _starting.UnionWith(starts.Select(start => start.Workstream.Key));

        foreach (CardStart start in starts)
        {
            Changed?.Invoke(start.Workstream.Key);
        }

        for (int index = 0; index < starts.Count; index++)
        {
            CardStart start = starts[index];
            scope.Say(Saying(starts, index));
            LaunchOutcome outcome;

            try
            {
                outcome = await off(scope, start.Open);
            }
            catch (Exception failure) when (failure is not OutOfMemoryException)
            {
                outcome = Refused(start, failure);
            }

            _starting.Remove(start.Workstream.Key);
            Changed?.Invoke(start.Workstream.Key);
            Applied(() => started(start, outcome), start.Workstream.Title);
        }

        Applied(finished, string.Join(", ", starts.Select(start => start.Workstream.Title)));
    }

    private void Applied(Action apply, string cards)
    {
        try
        {
            apply();
        }
        catch (Exception failure) when (failure is not OutOfMemoryException)
        {
            Failed?.Invoke(failure, cards);
        }
    }

    private static LaunchOutcome Opened(CardStart start)
    {
        try
        {
            return start.Open();
        }
        catch (Exception failure) when (failure is not OutOfMemoryException)
        {
            return Refused(start, failure);
        }
    }

    private static LaunchOutcome Refused(CardStart start, Exception failure) =>
        new(null, StartNotice.Refusal(start.Workstream.Title, failure.Message), null);

    private static string Saying(IReadOnlyList<CardStart> starts, int index) => starts.Count == 1
        ? $"Starting {starts[0].Workstream.Title}…"
        : $"Starting {index + 1} of {starts.Count}: {starts[index].Workstream.Title}…";
}
