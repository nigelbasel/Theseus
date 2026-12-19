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
public sealed class StartRefusals(
    Action<string, string?> mark,
    Action<IReadOnlyList<WaitingStartRefusalRow>> show,
    Func<string, string?> projectFileOf,
    Action<string> openFile,
    Action<string> startAgain,
    Action<string> showCard)
{
    private readonly HashSet<string> _heldBack = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _askedBy = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, (string Title, string Reason, string? Project)> _refused = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Records that <paramref name="workstream"/> did not start, and why.</summary>
    public void Refused(Workstream workstream, string reason)
    {
        ArgumentNullException.ThrowIfNull(workstream);

        _refused[workstream.Key] = (workstream.Title, reason, workstream.Project);
        _heldBack.Remove(workstream.Key);
        mark(workstream.Key, reason);
        Show();
    }

    /// <summary>Remembers which card's session asked for a start that launched, until the card's next start.</summary>
    public void Launched(string key, string askedBy) => _askedBy[key] = askedBy;

    /// <summary>The card whose session asked for this card's last start, once; null when none did.</summary>
    public string? TakeAskedBy(string key) => _askedBy.Remove(key, out string? askedBy) ? askedBy : null;

    /// <summary>
    /// Records on the card's own face why it did not start when the owner's own pause, stop, close or archive held it back:
    /// nothing waits for the owner there.
    /// </summary>
    public void HeldBack(string key, string reason)
    {
        Dismiss(key);
        _heldBack.Add(key);
        mark(key, reason);
    }

    /// <summary>Forgets what held a card's start back once the owner has lifted it. Told of each card at every refresh.</summary>
    public void Recheck(string key, bool isStillHeld)
    {
        if (!isStillHeld && _heldBack.Contains(key))
        {
            Forget(key);
        }
    }

    /// <summary>Forgets why a card was refused, once it starts or is about to be asked again.</summary>
    public void Forget(string key)
    {
        _heldBack.Remove(key);
        _askedBy.Remove(key);
        mark(key, null);
        Dismiss(key);
    }

    private void Dismiss(string key)
    {
        if (_refused.Remove(key))
        {
            Show();
        }
    }

    /// <summary>Why a card's last start was refused, or null once it starts, is asked to again, or the owner dismisses it.</summary>
    public string? WhyNot(string key) => _refused.TryGetValue(key, out (string Title, string Reason, string? Project) entry) ? entry.Reason : null;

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
