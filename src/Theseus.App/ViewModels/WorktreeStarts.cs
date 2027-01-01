using Theseus.Model.Domain;
using Theseus.Model.Worktrees;

namespace Theseus.App.ViewModels;

/// <summary>
/// The worktrees a start needs, made before its sessions open: off the window's thread when <see cref="OffThread"/> is
/// set, so a slow git leaves the board answering, and in place when the caller counts the start as soon as it returns.
/// A card whose worktrees are still being made is not started a second time meanwhile, and a card that is no longer
/// startable by the time they are made, because it was paused, closed, removed or started some other way, is not launched.
/// </summary>
/// <param name="git">The git they are made with.</param>
/// <param name="requestFor">What a card needs, or null when it needs none.</param>
/// <param name="heldBack">Hears of each card that could no longer start once its worktrees were made, and why.</param>
/// <param name="refused">Hears of each card whose worktrees could not be made, and why.</param>
public sealed class WorktreeStarts(Func<IGit> git, Func<Workstream, WorktreeRequest?> requestFor, Action<Workstream, string> heldBack, Action<Workstream, string> refused)
{
    private readonly HashSet<string> _making = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Why a card can no longer be started, asked again when its worktrees were made off the window's thread; null when it
    /// still can. Unset, every card still can.
    /// </summary>
    public Func<Workstream, string?>? WhyNotNow { get; set; }

    /// <summary>Runs the git work away from the window's thread. Unset, it runs in place.</summary>
    public Func<BusyScope, Func<IReadOnlyList<WorktreePreparation?>>, Task<IReadOnlyList<WorktreePreparation?>>>? OffThread { get; set; }

    /// <summary>Told of a card whose start has begun or ended here.</summary>
    public Action<string>? Changed { get; set; }

    /// <summary>Whether a card is starting or running, by its key, asked when a launch fails part way. Unset, every card may be.</summary>
    public Func<string, bool>? IsUnderWay { get; init; }

    /// <summary>Whether a card's worktrees are being made.</summary>
    public bool IsMaking(string key) => _making.Contains(key);

    /// <summary>Shows the work named as under way until disposed. Unset, nothing is shown.</summary>
    public Func<string, BusyScope> Busy { get; set; } = _ => BusyScope.Unshown;

    /// <summary>
    /// Makes what <paramref name="workstreams"/> need and hands each card and its preparation, null for a card that needs
    /// none, to <paramref name="launch"/>: at once, or once git is done when it was put off the window's thread.
    /// <paramref name="say"/> hears that it was put off, and which cards are already being made ready and left out;
    /// <paramref name="failed"/> hears why nothing is launched: git failed, or every card is already being made ready.
    /// </summary>
    public void Start(IReadOnlyList<Workstream> workstreams, bool inPlace, Action<string> say, Action<string> failed,
        Action<IReadOnlyList<Workstream>, IReadOnlyList<WorktreePreparation?>> launch)
    {
        List<Workstream> wanted = [.. workstreams.Where(workstream => !_making.Contains(workstream.Key))];

        if (wanted.Count < workstreams.Count)
        {
            string already = $"{Titles([.. workstreams.Except(wanted)])} is already starting: its worktrees are being made.";
            say(already);

            if (wanted.Count == 0)
            {
                failed(already);

                return;
            }
        }

        List<WorktreeRequest?> requests = [.. wanted.Select(requestFor)];
        IGit made = git();
        Func<IReadOnlyList<WorktreePreparation?>> prepare = () => [.. requests.Select(request => request is null ? null : new WorktreePreparer(made).Prepare(request))];

        if (inPlace || requests.All(request => request is null) || OffThread is not { } off)
        {
            launch(wanted, prepare());

            return;
        }

        say($"Making the worktrees for {Titles(wanted)}…");
        _ = LaunchWhenMade(wanted, busy => off(busy, prepare), failed, launch);
    }

    /// <summary>Makes one card's worktrees in place.</summary>
    public WorktreePreparation Prepare(WorktreeRequest request) => new WorktreePreparer(git()).Prepare(request);

    private async Task LaunchWhenMade(IReadOnlyList<Workstream> workstreams, Func<BusyScope, Task<IReadOnlyList<WorktreePreparation?>>> make,
        Action<string> failed, Action<IReadOnlyList<Workstream>, IReadOnlyList<WorktreePreparation?>> launch)
    {
        foreach (Workstream workstream in workstreams)
        {
            _making.Add(workstream.Key);
            Changed?.Invoke(workstream.Key);
        }

        using BusyScope busy = Busy($"Making the worktrees for {Titles(workstreams)}…");

        bool isLaunching = false;

        try
        {
            IReadOnlyList<WorktreePreparation?> prepared = await make(busy);
            isLaunching = true;
            Made(workstreams);
            List<(Workstream Card, WorktreePreparation? Prepared)> still = [];

            foreach ((Workstream card, WorktreePreparation? preparation) in workstreams.Zip(prepared))
            {
                if (WhyNotNow?.Invoke(card) is { } why)
                {
                    heldBack(card, why);
                    failed($"{card.Title} was not started once its worktrees were made: {why}.");
                }
                else
                {
                    still.Add((card, preparation));
                }
            }

            if (still.Count > 0)
            {
                launch([.. still.Select(each => each.Card)], [.. still.Select(each => each.Prepared)]);
            }
        }
        catch (Exception failure) when (failure is not OutOfMemoryException)
        {
            Made(workstreams);

            // Once the launch has begun some of them may be running, and those are not called refused.
            foreach (Workstream workstream in workstreams.Where(each => !isLaunching || IsUnderWay?.Invoke(each.Key) == false))
            {
                refused(workstream, failure.Message);
            }

            failed($"Not started: {Titles(workstreams)} could not be started once its worktrees were asked for ({failure.Message}).");
        }
    }

    private void Made(IReadOnlyList<Workstream> workstreams)
    {
        foreach (Workstream workstream in workstreams)
        {
            _making.Remove(workstream.Key);
            Changed?.Invoke(workstream.Key);
        }
    }

    private static string Titles(IReadOnlyList<Workstream> workstreams) => string.Join(", ", workstreams.Select(workstream => workstream.Title));
}
