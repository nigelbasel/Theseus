using System.Globalization;
using Theseus.Model.Projects;

namespace Theseus.App.ViewModels;

/// <summary>One week on the Measures tab.</summary>
public sealed record MeasuresWeekRow
{
    /// <summary>A week's figures in words.</summary>
    public MeasuresWeekRow(WeekMeasures week)
    {
        ArgumentNullException.ThrowIfNull(week);

        Week = week.Monday.ToString("d MMM yyyy", CultureInfo.InvariantCulture);
        CameRight = Number(week.CameRight);
        Passes = week.AveragePasses?.ToString("0.0", CultureInfo.InvariantCulture) ?? string.Empty;
        Findings = Number(week.Findings);
        Failures = Number(week.Failures);
        SentBack = Number(week.SentBack);
    }

    public string Week { get; }

    public string CameRight { get; }

    public string Passes { get; }

    public string Findings { get; }

    public string Failures { get; }

    public string SentBack { get; }

    /// <summary>The row as a screen reader says it.</summary>
    public string Spoken => $"Week of {Week}: {CameRight} came right{(Passes.Length == 0 ? string.Empty : $", in {Passes} passes on average")}, "
                            + $"{Findings} findings, {Failures} failures, {SentBack} sent back";

    private static string Number(int count) => count.ToString("N0", CultureInfo.InvariantCulture);
}
