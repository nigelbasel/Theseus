using System.Globalization;
using System.IO;
using System.Text;
using Theseus.Model.Projects;

namespace Theseus.App.ViewModels;

/// <summary>
/// The Measures tab of a project: how well the factory works on it, by week and by step, and its export as CSV. The
/// figures are worked out in the background.
/// </summary>
public sealed class MeasuresViewModel : ObservableObject
{
    private readonly string _project;
    private ProjectMeasures? _measures;
    private int _reading;
    private bool _readFailed;
    private string _summary = string.Empty;
    private string _findings = string.Empty;
    private string _leftOut = string.Empty;
    private string _notice = string.Empty;
    private IReadOnlyList<MeasuresWeekRow> _weeks = [];
    private IReadOnlyList<MeasuresStepRow> _steps = [];

    /// <summary>The measures of a project, by name; none are read until asked.</summary>
    public MeasuresViewModel(string project)
    {
        _project = project;
        ExportCommand = new Command(_ => { Exporting = ExportAsync(); }, _ => _measures is { Steps.Count: > 0 }, this);
    }

    /// <summary>Runs what is done in the background, named on the busy line; set by the app.</summary>
    public ShownWork Work { get; init; } = ShownWork.Unshown;

    /// <summary>Asks where to save the file of this suggested name; null when cancelled. Set by the view.</summary>
    public Func<string, string?>? AskSavePath { get; set; }

    /// <summary>The project's figures in one line.</summary>
    public string Summary
    {
        get => _summary;
        private set => Set(ref _summary, value);
    }

    /// <summary>What the reviews found, by kind.</summary>
    public string Findings
    {
        get => _findings;
        private set => Set(ref _findings, value);
    }

    /// <summary>How many steps are not in the figures, and why; empty with none.</summary>
    public string LeftOut
    {
        get => _leftOut;
        private set => Set(ref _leftOut, value);
    }

    /// <summary>What the tab is doing, or what the last export did.</summary>
    public string Notice
    {
        get => _notice;
        private set => Set(ref _notice, value);
    }

    /// <summary>Each week, latest first.</summary>
    public IReadOnlyList<MeasuresWeekRow> Weeks
    {
        get => _weeks;
        private set => Set(ref _weeks, value);
    }

    /// <summary>Each step, in the plan's order.</summary>
    public IReadOnlyList<MeasuresStepRow> Steps
    {
        get => _steps;
        private set => Set(ref _steps, value);
    }

    /// <summary>Export CSV….</summary>
    public Command ExportCommand { get; }

    /// <summary>The export under way, or the last one.</summary>
    public Task Exporting { get; private set; } = Task.CompletedTask;

    /// <summary>Works the measures out again; a reading overtaken by a later one is dropped.</summary>
    /// <param name="pieces">The project's pieces of work.</param>
    /// <param name="sentBack">Reads everything sent back; called in the background.</param>
    public async Task ReadAsync(IReadOnlyList<PieceOfWork> pieces, Func<IReadOnlyList<SentBack>> sentBack)
    {
        int reading = ++_reading;

        if (_measures is null)
        {
            Notice = "Working out the measures…";
        }

        try
        {
            (ProjectMeasures measures, IReadOnlyList<MeasuresWeekRow> weeks, IReadOnlyList<MeasuresStepRow> steps) = await Work.Run($"Working out {_project}'s measures…", () => Rows(pieces, sentBack));

            if (reading == _reading)
            {
                Show(measures, weeks, steps);
            }
        }
        catch (Exception failed) when ((failed is IOException or UnauthorizedAccessException) && reading == _reading)
        {
            _readFailed = true;
            Notice = $"The measures could not be read: {failed.Message}";
        }
    }

    private (ProjectMeasures Measures, IReadOnlyList<MeasuresWeekRow> Weeks, IReadOnlyList<MeasuresStepRow> Steps) Rows(
        IReadOnlyList<PieceOfWork> pieces, Func<IReadOnlyList<SentBack>> sentBack)
    {
        ProjectMeasures measures = new(_project, pieces, sentBack(), TimeZoneInfo.Local);

        return (measures, [.. measures.Weeks.Select(week => new MeasuresWeekRow(week))], [.. measures.Steps.Select(step => new MeasuresStepRow(step))]);
    }

    // A list that says the same is kept, so a refresh of the board leaves its scroll and selection alone.
    private void Show(ProjectMeasures measures, IReadOnlyList<MeasuresWeekRow> weeks, IReadOnlyList<MeasuresStepRow> steps)
    {
        if (_measures is null || _readFailed)
        {
            Notice = string.Empty;
        }

        _readFailed = false;
        _measures = measures;
        Summary = measures.Steps.Count == 0 ? "No step has been reviewed and tested, or sent back, yet." : Sentence(measures);
        Findings = measures.Findings.Total == 0 ? string.Empty : $"Review findings by kind, {measures.Findings.Words}";
        LeftOut = measures.LeftOut switch
        {
            0 => string.Empty,
            1 => "1 step is left out: Theseus has not checked it, and you have not sent it back.",
            int many => $"{Number(many)} steps are left out: Theseus has not checked them, and you have not sent them back.",
        };
        Weeks = Weeks.SequenceEqual(weeks) ? Weeks : weeks;
        Steps = Steps.SequenceEqual(steps) ? Steps : steps;
        Raise(nameof(ExportCommand));
    }

    private static string Sentence(ProjectMeasures measures) =>
        $"{Number(measures.CameRight)} of {Count(measures.Checked, "step")} checked came right"
        + (measures.AveragePasses is { } passes ? $", in {passes.ToString("0.0", CultureInfo.InvariantCulture)} passes on average" : string.Empty)
        + $" · {Count(measures.Findings.Total, "review finding")} · {Count(measures.Failures, "failure")} · sent back {Count(measures.SentBack, "time")}";

    private async Task ExportAsync()
    {
        string name = $"{_project} measures {DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.csv";

        if (_measures is not { } measures || AskSavePath?.Invoke(name) is not { } path)
        {
            return;
        }

        Notice = $"Saving {path}…";

        try
        {
            await Work.Run($"Saving {_project}'s measures…", () => File.WriteAllText(path, new MeasuresCsv(measures).Text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true)));
            Notice = $"Saved {path}";
        }
        catch (Exception failed) when (failed is IOException or UnauthorizedAccessException)
        {
            Notice = $"Could not save {path}: {failed.Message}";
        }
    }

    private static string Count(int count, string one) => $"{Number(count)} {(count == 1 ? one : one + "s")}";

    private static string Number(int count) => count.ToString("N0", CultureInfo.InvariantCulture);
}
