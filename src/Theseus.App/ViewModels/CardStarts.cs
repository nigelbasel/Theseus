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
    public Func<Func<LaunchOutcome>, Task<LaunchOutcome>>? OffThread { get; set; }

    /// <summary>Told of a card whose start has begun or ended here.</summary>
    public Action<string>? Changed { get; set; }

    /// <summary>Whether a card waits to open.</summary>
    public bool IsStarting(string key) => _starting.Contains(key);

    /// <summary>
    /// Opens <paramref name="asked"/> in order, telling <paramref name="started"/> how each went and then
    /// <paramref name="finished"/>: at once when <paramref name="inPlace"/>, or as each opens when put off the window's thread.
    /// <paramref name="said"/> hears of a card left out because it is still waiting to open from an earlier start.
    /// </summary>
    public void Run(IReadOnlyList<CardStart> asked, bool inPlace, Action<string> said, Action<CardStart, LaunchOutcome> started, Action finished)
    {
        ArgumentNullException.ThrowIfNull(asked);
        ArgumentNullException.ThrowIfNull(said);

        List<CardStart> starts = [.. asked.Where(start => !_starting.Contains(start.Workstream.Key))];

        foreach (CardStart waiting in asked.Except(starts))
        {
            said($"{waiting.Workstream.Title} is already starting.");
        }

        if (inPlace || OffThread is not { } off || starts.All(start => start.OnTheWindowsThread))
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

    private async Task OneAfterAnother(IReadOnlyList<CardStart> starts, Func<Func<LaunchOutcome>, Task<LaunchOutcome>> off,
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
                outcome = start.OnTheWindowsThread ? start.Open() : await off(start.Open);
            }
            catch (Exception failure) when (failure is not OutOfMemoryException)
            {
                outcome = Refused(start, failure);
            }

            _starting.Remove(start.Workstream.Key);
            Changed?.Invoke(start.Workstream.Key);
            started(start, outcome);
        }

        finished();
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
