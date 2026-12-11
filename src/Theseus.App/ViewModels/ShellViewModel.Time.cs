namespace Theseus.App.ViewModels;

public sealed partial class ShellViewModel
{
    /// <summary>What was worked on today, written to a file and shown.</summary>
    public DayReportViewModel DayReport { get; }

    public TimeFigures Figures { get; } = new();
}
