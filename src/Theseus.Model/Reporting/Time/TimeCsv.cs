using System.Text;
using Theseus.Model.Primitives;

namespace Theseus.Model.Reporting.Time;

/// <summary>
/// Export CSV: the current tab's rows exactly as shown. The caller writes it as UTF-8 with a byte-order mark
/// (<see cref="Encoding"/>) so Excel opens it cleanly (SUGGESTIONS.md section 2). Nothing here holds an opening prompt or
/// a transcript path.
/// </summary>
public static class TimeCsv
{
    /// <summary>UTF-8 with a byte-order mark.</summary>
    public static Encoding Encoding { get; } = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);

    /// <summary>The Summary tab.</summary>
    public static string Summary(TimeTable table)
    {
        ArgumentNullException.ThrowIfNull(table);

        CsvText text = new();
        text.Line(TimeColumns.SummaryHeadings(table));

        foreach (TimeRow row in TimeColumns.SummaryRows(table))
        {
            text.Line(TimeColumns.SummaryCells(table, row));
        }

        return text.ToString();
    }

    /// <summary>The Detailed tab, or any set of intervals.</summary>
    public static string Detail(IEnumerable<TimeFact> facts)
    {
        ArgumentNullException.ThrowIfNull(facts);

        CsvText text = new();
        text.Line(TimeColumns.DetailHeadings);

        foreach (TimeFact fact in facts)
        {
            text.Line(TimeColumns.DetailCells(fact));
        }

        return text.ToString();
    }
}
