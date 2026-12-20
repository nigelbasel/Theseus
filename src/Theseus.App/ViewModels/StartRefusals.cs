using Theseus.Model.Domain;
using Theseus.Model.Launching;
using Theseus.Model.Projects;
using Theseus.Model.Settings;
using Theseus.ViewModels.Primitives;

namespace Theseus.App.ViewModels;

/// <summary>
/// Starts that were refused, kept on Waiting for you with why until the card starts or the owner dismisses the row.
/// </summary>
/// <param name="mark">Tells a card's own face why its start was refused, or with null that it is asked again or has started.</param>
/// <param name="show">Puts the rows on Waiting for you.</param>
/// <param name="projectFileOf">The project.md a project's rows are corrected in, or null when it cannot be read.</param>
/// <param name="openFile">Opens a file.</param>
/// <param name="startAgain">Starts a card again by its key.</param>
/// <param name="showCard">Goes to a card, by its key, on the board or in its project.</param>
/// <param name="tell">Tells a card's session something, by the card's key.</param>
/// <param name="isUnderWay">Whether a card is starting, queued or running, by its key: a later start of it says nothing about that one.</param>
/// <param name="clock">The time now.</param>
public sealed class StartRefusals(
    Action<string, string?> mark,
    Action<IReadOnlyList<WaitingStartRefusalRow>> show,
    Func<string, string?> projectFileOf,
    Action<string> openFile,
    Action<string> startAgain,
    Action<string> showCard,
    Action<string, string> tell,
    Func<string, bool> isUnderWay,
    Func<DateTimeOffset> clock)
{
    // A refresh applied this soon after a start failed may still show the card live from what was read before it.
    private static readonly TimeSpan ReadBefore = TimeSpan.FromSeconds(30);

    private readonly HashSet<string> _heldBack = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, (string Title, string By)> _askedBy = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, (string Title, string Reason, string? Project, DateTimeOffset At)> _refused = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Records that <paramref name="workstream"/> did not start, and why.</summary>
    public void Refused(Workstream workstream, string reason)
    {
        ArgumentNullException.ThrowIfNull(workstream);

        _refused[workstream.Key] = (workstream.Title, reason, workstream.Project, clock());
        _heldBack.Remove(workstream.Key);
        mark(workstream.Key, reason);
        Show();
        TellWhoAsked(workstream.Key, reason);
    }

    /// <summary>
    /// Remembers which card's session asked for a start, to be told if it comes to nothing once the session has its answer;
    /// null when no session did, or it has not been answered yet.
    /// </summary>
    public void AskedBy(Workstream workstream, string? askedBy)
    {
        ArgumentNullException.ThrowIfNull(workstream);

        _askedBy.Remove(workstream.Key);

        if (askedBy is not null)
        {
            _askedBy[workstream.Key] = (workstream.Title, askedBy);
        }
    }

    /// <summary>Remembers which card's session asked for these starts, as for one; a card already under way keeps the one that started it.</summary>
    public void AskedBy(IEnumerable<Workstream> workstreams, string? askedBy)
    {
        foreach (Workstream workstream in workstreams.Where(each => !isUnderWay(each.Key)))
        {
            AskedBy(workstream, askedBy);
        }
    }

    /// <summary>Tells the session that asked for a card's start, if one did, that it did not start after all; once per start.</summary>
    public void TellWhoAsked(string key, string reason)
    {
        if (_askedBy.Remove(key, out (string Title, string By) asked))
        {
            tell(asked.By, $"{asked.Title}, which you asked to start, did not start after all: {reason.TrimEnd('.')}.");
        }
    }

    /// <summary>Tells the sessions that asked for these cards' starts, if any did, why they were not started.</summary>
    public void TellWhoAsked(IEnumerable<Workstream> workstreams, string reason)
    {
        foreach (Workstream workstream in workstreams.Where(each => !isUnderWay(each.Key)))
        {
            TellWhoAsked(workstream.Key, reason);
        }
    }

    /// <summary>
    /// Records on the card's own face why it did not start when the owner's own pause, stop, close or archive held it back:
    /// nothing waits for the owner there.
    /// </summary>
    public void HeldBack(string key, string reason)
    {
        Dismiss(key);
        _heldBack.Add(key);
        mark(key, reason);
        TellWhoAsked(key, reason);
    }

    /// <summary>
    /// Told of each card at every refresh: forgets what held a card's start back once the owner has lifted it, and says a
    /// refusal on the card's face again, which a refresh read before the start failed may have cleared, until a session is
    /// seen running on it.
    /// </summary>
    public void Recheck(string key, bool isStillHeld, bool isLive)
    {
        if (!isLive && WhyNot(key) is { } why)
        {
            mark(key, why);
        }
        else if (isLive && _refused.TryGetValue(key, out (string Title, string Reason, string? Project, DateTimeOffset At) entry) && clock() - entry.At > ReadBefore)
        {
            Dismiss(key);
        }

        if (!isStillHeld && _heldBack.Contains(key))
        {
            Forget(key);
        }
    }

    /// <summary>Forgets why a card was refused, once it starts or is about to be asked again.</summary>
    public void Forget(string key)
    {
        _heldBack.Remove(key);
        mark(key, null);
        Dismiss(key);
    }

    /// <summary>Forgets why a card was refused and who asked for its last start: Theseus started it for nobody who waits to be told.</summary>
    public void StartedAfresh(Workstream workstream)
    {
        AskedBy(workstream, null);
        Forget(workstream.Key);
    }

    private void Dismiss(string key)
    {
        if (_refused.Remove(key))
        {
            Show();
        }
    }

    /// <summary>Why a card's last start was refused, or null once it starts, is asked to again, or the owner dismisses it.</summary>
    public string? WhyNot(string key) => _refused.TryGetValue(key, out (string Title, string Reason, string? Project, DateTimeOffset At) entry) ? entry.Reason : null;

    /// <summary>Why a start just asked of a card opened nothing: its project or its marks held it back, or it was refused. Null when not known.</summary>
    public string? WhyNot(Workstream workstream, TheseusSettings settings, Func<string, string> projectTitle)
    {
        ArgumentNullException.ThrowIfNull(workstream);

        return new StartsHeldBack(settings, [workstream], byOwner: false, projectTitle).Said ?? WhyNot(workstream.Key)
            ?? (FlaggedStart.Among([workstream]).Count > 0 ? $"{workstream.Title} is marked paused or blocked" : null);
    }

    private void Show() => show([.. _refused.Select(entry => Row(entry.Key, entry.Value.Title, entry.Value.Reason, entry.Value.Project))]);

    private WaitingStartRefusalRow Row(string key, string title, string reason, string? project) =>
        new(key, title, reason, new Command(_ => Dismiss(key)))
        {
            OpenProjectFile = project is not null && projectFileOf(project) is { } file ? new Command(_ => openFile(file)) : null,
            StartAgain = new Command(_ => startAgain(key)),
            Show = new Command(_ => showCard(key)),
        };
}
