using Theseus.Model.Domain;
using Theseus.Model.Worktrees;

namespace Theseus.App.ViewModels;

/// <summary>
/// The worktrees a start needs, made before its sessions open: off the window's thread when <see cref="OffThread"/> is
/// set, so a slow git leaves the board answering, and in place when the caller counts the start as soon as it returns.
/// A card whose worktrees are still being made is not started a second time meanwhile, and a card that is no longer
/// startable by the time they are made, because it was paused, closed, removed or started some other way, is not launched.
/// </summary>
public sealed class WorktreeStarts(Func<IGit> git, Func<Workstream, WorktreeRequest?> requestFor)
{
    private readonly HashSet<string> _making = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Why a card can no longer be started, asked again when its worktrees were made off the window's thread; null when it
    /// still can. Unset, every card still can.
    /// </summary>
    public Func<Workstream, string?>? WhyNotNow { get; set; }

    /// <summary>Runs the git work away from the window's thread. Unset, it runs in place.</summary>
    public Func<Func<IReadOnlyList<WorktreePreparation?>>, Task<IReadOnlyList<WorktreePreparation?>>>? OffThread { get; set; }

    /// <summary>
    /// Makes what <paramref name="workstreams"/> need and hands each card and its preparation, null for a card that needs
    /// none, to <paramref name="launch"/>: at once, or once git is done when it was put off the window's thread.
    /// <paramref name="say"/> hears that it was put off, or that every card asked for is already being made ready;
    /// <paramref name="failed"/> hears why git failed, and nothing is launched.
    /// </summary>
    public void Start(IReadOnlyList<Workstream> workstreams, bool inPlace, Action<string> say, Action<string> failed,
        Action<IReadOnlyList<Workstream>, IReadOnlyList<WorktreePreparation?>> launch)
    {
        List<Workstream> wanted = [.. workstreams.Where(workstream => !_making.Contains(workstream.Key))];

        if (wanted.Count < workstreams.Count)
        {
            say($"{Titles([.. workstreams.Except(wanted)])} is already starting: its worktrees are being made.");
        }

        if (wanted.Count == 0)
        {
            return;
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
        _ = LaunchWhenMade(wanted, off(prepare), failed, launch);
    }

    /// <summary>
    /// The card ready to open in its worktrees, and the folders that were not among its extra directories before; the card
    /// as it was, and none, when its row names no repos.
    /// </summary>
    public (Workstream Ready, IReadOnlyList<string> Added) Ready(Workstream workstream, WorktreePreparation prepared, Func<string?, string, bool> sameFolder)
    {
        if (prepared.Repos.Count == 0)
        {
            return (workstream, []);
        }

        List<string> added = [.. prepared.Folders.Where(folder => !workstream.AddDirectories.Any(existing => sameFolder(existing, folder)))];

        return (workstream with
        {
            AddDirectories = [.. workstream.AddDirectories, .. added],
            StartInstruction = string.IsNullOrWhiteSpace(workstream.StartInstruction)
                ? prepared.Opening
                : $"{workstream.StartInstruction}{Environment.NewLine}{Environment.NewLine}{prepared.Opening}",
        }, added);
    }

    /// <summary>Makes one card's worktrees in place.</summary>
    public WorktreePreparation Prepare(WorktreeRequest request) => new WorktreePreparer(git()).Prepare(request);

    private async Task LaunchWhenMade(IReadOnlyList<Workstream> workstreams, Task<IReadOnlyList<WorktreePreparation?>> making,
        Action<string> failed, Action<IReadOnlyList<Workstream>, IReadOnlyList<WorktreePreparation?>> launch)
    {
        foreach (Workstream workstream in workstreams)
        {
            _making.Add(workstream.Key);
        }

        try
        {
            IReadOnlyList<WorktreePreparation?> prepared = await making;
            _making.ExceptWith(workstreams.Select(workstream => workstream.Key));
            List<(Workstream Card, WorktreePreparation? Prepared)> still = [];

            foreach ((Workstream card, WorktreePreparation? preparation) in workstreams.Zip(prepared))
            {
                if (WhyNotNow?.Invoke(card) is { } why)
                {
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
            _making.ExceptWith(workstreams.Select(workstream => workstream.Key));
            failed($"Not started: {Titles(workstreams)} could not be started once its worktrees were asked for ({failure.Message}).");
        }
    }

    private static string Titles(IReadOnlyList<Workstream> workstreams) => string.Join(", ", workstreams.Select(workstream => workstream.Title));
}
