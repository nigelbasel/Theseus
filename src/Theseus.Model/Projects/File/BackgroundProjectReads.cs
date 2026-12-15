using Theseus.Model.Diagnostics;

namespace Theseus.Model.Projects;

/// <summary>
/// Reads the projects off the caller's thread, one read at a time, when the projects folder in Settings changes or
/// <see cref="MarkStale()"/> says a file in it did. A project marked stale on its own is read alone and put in place of
/// its last reading. Results come back through <c>post</c>, on the caller's thread, and raise <see cref="Changed"/>.
/// With no folder set nothing runs.
/// </summary>
public sealed class BackgroundProjectReads
{
    private readonly IProjectReadings _projects;
    private readonly Action<Action> _post;
    private readonly RememberedProjects? _remembered;
    private readonly PieceIdBook? _pieceIds;

    private string? _folder;
    private ProjectMembers _members = ProjectMembers.None;
    private ProjectMembers? _rememberedMembers;
    private bool _hasRequested;
    private bool _stale;
    private Task _cleared = Task.CompletedTask;
    private readonly HashSet<string> _staleProjects = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ProjectFileReading> _replacedWhileReading = new(StringComparer.OrdinalIgnoreCase);
    private bool _hasPending;
    private string? _pending;

    /// <summary>Creates the reader.</summary>
    /// <param name="projects">Reads the projects folder, or one project in it; runs on a worker thread.</param>
    /// <param name="post">Runs an action on the caller's thread, such as the dispatcher's BeginInvoke.</param>
    /// <param name="remembered">Where the readable projects' names are kept between runs; null keeps none.</param>
    /// <param name="pieceIds">Gives every piece the projects name a stable id as each read lands (7.3); null gives none.</param>
    public BackgroundProjectReads(IProjectReadings projects, Action<Action> post,
        RememberedProjects? remembered = null, PieceIdBook? pieceIds = null)
    {
        _projects = projects;
        _post = post;
        _remembered = remembered;
        _pieceIds = pieceIds;
    }

    /// <summary>The projects as last read.</summary>
    public IReadOnlyList<ProjectFileReading> Current { get; private set; } = [];

    /// <summary>Whether this run's first read has landed.</summary>
    public bool HasLanded { get; private set; }

    /// <summary>
    /// Which card is in which project: from the latest read once one has landed; until then, the members remembered from
    /// the last run, so a start at launch is not held back and still opens in the project's window (1.1 PR 3 review,
    /// item 2; 1.1c AC 1).
    /// </summary>
    public ProjectMembers Members => HasLanded ? _members : _rememberedMembers ??= _remembered?.Load() ?? ProjectMembers.None;

    /// <summary>
    /// Every card each project's file has named, kept after the file stops reading (review of 1.1e PR 4, finding 1), from
    /// the last run's remembered members on.
    /// </summary>
    public ProjectMemberHistory History
    {
        get
        {
            if (!_historySeeded)
            {
                _historySeeded = true;
                _history.Remember(_remembered?.Load() ?? ProjectMembers.None);
            }

            return _history;
        }
    }

    private readonly ProjectMemberHistory _history = new();
    private bool _historySeeded;

    /// <summary>The projects that read, by name: those of <see cref="Members"/> before the first read lands.</summary>
    public IReadOnlySet<string> ReadableNames => HasLanded
        ? Current.Where(reading => reading.IsReadable).Select(reading => reading.Name).ToHashSet(StringComparer.OrdinalIgnoreCase)
        : Members.ByCard.Values.Select(member => member.Project).ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>Shows the work named as under way until disposed. Unset, nothing is shown.</summary>
    public Func<string, IDisposable>? Busy { get; set; }

    /// <summary>Whether a read is under way.</summary>
    public bool IsReading { get; private set; }

    /// <summary>Raised on the caller's thread when <see cref="Current"/> has been replaced.</summary>
    public event EventHandler? Changed;

    /// <summary>Says something in the projects folder changed, so the next <see cref="Request"/> reads it all again.</summary>
    public void MarkStale() => _stale = true;

    /// <summary>Says one project's files changed, so the next <see cref="Request"/> reads that project again.</summary>
    public void MarkStale(string project) => _staleProjects.Add(project);

    /// <summary>Marks stale what a change under the projects folder touched.</summary>
    public void MarkStale(ProjectFolderChange change)
    {
        ArgumentNullException.ThrowIfNull(change);

        if (change.Projects is null)
        {
            MarkStale();

            return;
        }

        _staleProjects.UnionWith(change.Projects);
    }

    /// <summary>Says which cards are at work, so the projects whose states that changes are read again.</summary>
    public void CardsAtWork(IEnumerable<string> cards)
    {
        HashSet<string> now = new(cards, StringComparer.OrdinalIgnoreCase);
        HashSet<string> changed = new(now, StringComparer.OrdinalIgnoreCase);
        changed.SymmetricExceptWith(_projects.ActiveCards);

        if (changed.Count == 0)
        {
            return;
        }

        _projects.ActiveCards = now;
        _staleProjects.UnionWith(changed.Select(Members.Of).OfType<ProjectMember>().Select(member => member.Project));
    }

    /// <summary>
    /// Puts in a project as Theseus has just written it, keeping its records as read, so a second edit made before the
    /// watcher's read lands is checked against, and placed by, the file as it now is (1.1c review, item 6).
    /// </summary>
    public void Replace(ProjectFileReading reading)
    {
        ArgumentNullException.ThrowIfNull(reading);

        if (!HasLanded)
        {
            return;
        }

        if (IsReading)
        {
            _replacedWhileReading[reading.Name] = reading;
        }

        Current = [.. Current.Select(each => string.Equals(each.Name, reading.Name, StringComparison.OrdinalIgnoreCase) ? reading : each)];

        if (_pieceIds?.GiveIds(Current) == true)
        {
            Task.Run(_pieceIds.Save);
        }

        _members = WithIds(ProjectMembers.From(Current));
        History.Remember(_members);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Asks for the projects folder to be read, if it changed or is stale. Never waits for the read.</summary>
    public void Request(string? folder)
    {
        string? key = string.IsNullOrWhiteSpace(folder) ? null : folder.Trim();

        if (IsReading)
        {
            // Asked during a read: decided again once it lands, since the files may have moved under it.
            _hasPending = true;
            _pending = key;

            return;
        }

        bool due = !_hasRequested || _stale || !string.Equals(key, _folder, StringComparison.OrdinalIgnoreCase);

        if (!due && (_staleProjects.Count == 0 || key is null || !HasLanded))
        {
            return;
        }

        _hasRequested = true;
        _stale = false;
        _folder = key;

        if (key is null)
        {
            _staleProjects.Clear();
            // A later read is kept after this, so what is remembered is always the latest.
            _cleared = _cleared.ContinueWith(_ => Kept([]), TaskScheduler.Default);
            Landed([], ProjectMembers.From([]));

            return;
        }

        IsReading = true;
        _replacedWhileReading.Clear();
        IDisposable? busy = Busy?.Invoke("Reading the projects…");
        IReadOnlyList<ProjectFileReading> before = Current;
        string[] only = due ? [] : [.. _staleProjects];
        _staleProjects.Clear();

        _cleared.ContinueWith(_ => Kept(only.Length == 0 ? ReadSafely(key) : ReadSafely(key, only, before)), TaskScheduler.Default).ContinueWith(task => _post(() =>
        {
            busy?.Dispose();
            LandedOver(task.Result.Readings, task.Result.Members);
            IsReading = false;

            if (_hasPending)
            {
                _hasPending = false;
                Request(_pending);
            }
        }), TaskScheduler.Default);
    }

    // Each project changed is read alone and put in its last reading's place; one whose file has gone drops out.
    private IReadOnlyList<ProjectFileReading> ReadSafely(string folder, IReadOnlyList<string> only, IReadOnlyList<ProjectFileReading> before)
    {
        try
        {
            Dictionary<string, ProjectFileReading> byName = before.ToDictionary(reading => reading.Name, StringComparer.OrdinalIgnoreCase);

            foreach (string name in only)
            {
                if (_projects.Read(folder, name) is { } reading)
                {
                    byName[name] = reading;
                }
                else
                {
                    byName.Remove(name);
                }
            }

            return [.. byName.Values.OrderBy(reading => reading.Name, StringComparer.OrdinalIgnoreCase)];
        }
        catch (Exception exception)
        {
            TheseusLog.Error(exception, "Reading the changed projects failed; reading them all");

            return ReadSafely(folder);
        }
    }

    private IReadOnlyList<ProjectFileReading> ReadSafely(string folder)
    {
        try
        {
            return _projects.ReadAll(folder);
        }
        catch (Exception exception)
        {
            TheseusLog.Error(exception, "Reading the projects failed");

            return [ProjectFileReading.Unreadable(Path.GetFileName(folder.TrimEnd('\\', '/')), $"could not be read: {exception.Message}")
                with { Folder = folder }];
        }
    }

    // With the read, off the caller's thread: the pieces get their ids, and what reads now is remembered for the next run's
    // first seconds, so the read lands without touching the disk.
    private (IReadOnlyList<ProjectFileReading> Readings, ProjectMembers Members) Kept(IReadOnlyList<ProjectFileReading> readings)
    {
        _pieceIds?.Update(readings);
        ProjectMembers members = WithIds(ProjectMembers.From(readings));
        _remembered?.Remember(WithIds(ProjectUpdate.KeepBroken(members, _remembered.Load(), readings)));

        return (readings, members);
    }

    // A project changed while the read was under way keeps the change: the read may have been made before it.
    private void LandedOver(IReadOnlyList<ProjectFileReading> readings, ProjectMembers members)
    {
        if (_replacedWhileReading.Count == 0)
        {
            Landed(readings, members);

            return;
        }

        IReadOnlyList<ProjectFileReading> kept = [.. readings.Select(reading => _replacedWhileReading.GetValueOrDefault(reading.Name, reading))];
        Landed(kept, WithIds(ProjectMembers.From(kept)));
    }

    private void Landed(IReadOnlyList<ProjectFileReading> readings, ProjectMembers members)
    {
        HasLanded = true;
        _members = members;
        History.Remember(_members);
        Current = readings;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private ProjectMembers WithIds(ProjectMembers members) =>
        _pieceIds is null ? members : members.WithPieceIds(member => _pieceIds.IdFor(member.Project, member.Slug));
}
