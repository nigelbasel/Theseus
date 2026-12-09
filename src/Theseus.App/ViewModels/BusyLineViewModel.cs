namespace Theseus.App.ViewModels;

/// <summary>
/// The line under the toolbar that names what is under way, while it lasts: the latest job, and how many more. On the
/// window's thread.
/// </summary>
public sealed class BusyLineViewModel : ObservableObject
{
    private readonly List<Job> _jobs = [];

    /// <summary>What is under way; empty when nothing.</summary>
    public string Text => _jobs.Count switch
    {
        0 => string.Empty,
        1 => _jobs[0].What,
        _ => $"{_jobs[^1].What} (and {_jobs.Count - 1} more)",
    };

    /// <summary>Whether anything is under way.</summary>
    public bool IsBusy => _jobs.Count > 0;

    /// <summary>Shows the window as busy, such as with the wait cursor, until disposed. Set by the app; unset, only the line shows.</summary>
    public Func<IDisposable>? ShowBusy { get; set; }

    /// <summary>Names work the window waits for, with the wait cursor, until the scope is disposed.</summary>
    public BusyScope Show(string what) => Add(what, ShowBusy?.Invoke());

    /// <summary>Names work under way in the background until the scope is disposed; nothing waits for it, so no wait cursor.</summary>
    public BusyScope Begin(string what) => Add(what, null);

    private BusyScope Add(string what, IDisposable? shown)
    {
        Job job = new(what);
        _jobs.Add(job);
        Changed();

        return new BusyScope(shown, () =>
        {
            _jobs.Remove(job);
            Changed();
        }, said =>
        {
            job.What = said;
            Changed();
        });
    }

    private void Changed()
    {
        Raise(nameof(Text));
        Raise(nameof(IsBusy));
    }

    private sealed class Job(string what)
    {
        public string What { get; set; } = what;
    }
}
