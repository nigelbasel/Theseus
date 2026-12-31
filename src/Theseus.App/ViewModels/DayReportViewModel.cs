using Theseus.App.Services;
using Theseus.Model.Abstractions;
using Theseus.Model.Domain;
using Theseus.Model.Reporting;
using Theseus.Model.Sessions;
using Theseus.Model.Stopping;
using Theseus.ViewModels.Ports;

namespace Theseus.App.ViewModels;

/// <summary>
/// The day's report: what was worked on, for how long, and which tabs can be closed.
///
/// It is written to a file as well as shown, because the reason it exists is that time logged by hand
/// is unreliable — and something you can paste into a worklog is worth more than something you can
/// only read. The file is the artefact; this window is a way of looking at it without leaving the
/// board.
/// </summary>
public sealed class DayReportViewModel : ObservableObject
{
    private readonly IRunLog _runs;
    private readonly Func<IReadOnlyList<Workstream>> _workstreams;
    private readonly Func<SessionRegistrySnapshot> _sessions;
    private readonly IDesktop _desktop;
    private readonly string _folder;
    private readonly Func<string, Func<Action>, Task> _offThread;
    private readonly Lock _writing = new();
    private int _builds;
    private bool _isOpen;
    private string _markdown = string.Empty;
    private string _path = string.Empty;
    private DateOnly _day = DateOnly.FromDateTime(DateTime.Now);

    /// <summary>Creates the report over the run log it reads.</summary>
    /// <param name="offThread">Runs work off the window's thread, shown as named, then what it gives back on it.</param>
    public DayReportViewModel(
        IRunLog runs, Func<IReadOnlyList<Workstream>> workstreams, Func<SessionRegistrySnapshot> sessions, IDesktop desktop, string folder,
        Func<string, Func<Action>, Task> offThread)
    {
        _offThread = offThread;
        _desktop = desktop;
        _folder = folder;
        _runs = runs;
        _workstreams = workstreams;
        _sessions = sessions;

        OpenCommand = new Command(async _ =>
        {
            await BuildAsync(DateOnly.FromDateTime(DateTime.Now));
            IsOpen = true;
        });

        CloseCommand = new Command(_ => IsOpen = false);
        RefreshCommand = new Command(async _ => await BuildAsync(_day));
        YesterdayCommand = new Command(async _ => await BuildAsync(_day.AddDays(-1)));
        TomorrowCommand = new Command(async _ => await BuildAsync(_day.AddDays(1)),
            _ => _day < DateOnly.FromDateTime(DateTime.Now), this);
        OpenFolderCommand = new Command(_ => Reveal(_folder));
    }

    /// <summary>Builds today's report and shows it.</summary>
    public Command OpenCommand { get; }

    /// <summary>Hides it.</summary>
    public Command CloseCommand { get; }

    /// <summary>Builds the shown day again, for a day still in progress.</summary>
    public Command RefreshCommand { get; }

    /// <summary>Looks at the day before.</summary>
    public Command YesterdayCommand { get; }

    /// <summary>Looks at the day after, up to today.</summary>
    public Command TomorrowCommand { get; }

    /// <summary>Opens the folder the reports are kept in.</summary>
    public Command OpenFolderCommand { get; }

    /// <summary>Whether the report is showing.</summary>
    public bool IsOpen
    {
        get => _isOpen;
        set => Set(ref _isOpen, value);
    }

    /// <summary>The report itself.</summary>
    public string Markdown
    {
        get => _markdown;
        private set => Set(ref _markdown, value);
    }

    /// <summary>Where it was written, shown so the file can be found.</summary>
    public string Path
    {
        get => _path;
        private set => Set(ref _path, value);
    }

    /// <summary>Which day is being shown.</summary>
    public string Day => _day.ToString("dddd d MMMM");

    /// <summary>
    /// Builds one day's report and writes it. Writing on every look is deliberate: a day still in
    /// progress changes, and the file should say what was true when it was last asked rather than
    /// whatever it said the first time.
    /// </summary>
    private async Task BuildAsync(DateOnly day)
    {
        _day = day;
        int build = ++_builds;
        IReadOnlyList<Workstream> workstreams = [.. _workstreams()];
        SessionRegistrySnapshot sessions = _sessions();

        await _offThread("Writing the day report…", () =>
        {
            IReadOnlyList<DayReportEntry> entries = DayReport.For(
                day, _runs.Read(), workstreams, key => HandedOver(workstreams, key, day),
                sessionId => sessions.WithSessionId(sessionId).Count > 0, DateTimeOffset.Now);
            string markdown = DayReportMarkdown.For(day, entries);
            string path;

            // Two looks at the same day write the same file.
            lock (_writing)
            {
                path = DayReportFile.Write(_folder, day, markdown) ?? "could not be written";
            }

            return () => Show(markdown, path, build);
        });
    }

    private void Show(string markdown, string path, int build)
    {
        if (build != _builds)
        {
            return;
        }

        Markdown = markdown;
        Path = path;
        Raise(nameof(Day));
    }

    /// <summary>
    /// Whether a workstream's handover was written on the day being reported on. It reads the file's
    /// timestamp, which is why it is here and not in the report itself.
    /// </summary>
    private static bool HandedOver(IReadOnlyList<Workstream> workstreams, string key, DateOnly day)
    {
        Workstream? workstream = workstreams.FirstOrDefault(candidate =>
            string.Equals(candidate.Key, key, StringComparison.OrdinalIgnoreCase));

        if (workstream is null || HandoffPath.For(workstream) is not { } path)
        {
            return false;
        }

        try
        {
            return System.IO.File.Exists(path)
                   && DateOnly.FromDateTime(System.IO.File.GetLastWriteTime(path)) == day;
        }
        catch (Exception exception) when (exception is System.IO.IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private void Reveal(string path)
    {
        try
        {
            System.IO.Directory.CreateDirectory(path);
            _desktop.Open(path);
        }
        catch (Exception exception)
            when (exception is System.ComponentModel.Win32Exception or System.IO.IOException)
        {
            // Nothing to be done about a folder that will not open, and nothing worth saying.
        }
    }
}
