using System.Text;

namespace Theseus.Model.Primitives;

/// <summary>Comma-separated text, built a line at a time: a cell is quoted only where it must be.</summary>
public sealed class CsvText
{
    private readonly StringBuilder _text = new();

    /// <summary>Adds a line of cells.</summary>
    public void Line(IEnumerable<string> cells) => _text.AppendJoin(',', cells.Select(Quote)).Append("\r\n");

    /// <inheritdoc />
    public override string ToString() => _text.ToString();

    private static string Quote(string cell) =>
        cell.IndexOfAny([',', '"', '\r', '\n']) >= 0 ? "\"" + cell.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"" : cell;
}
