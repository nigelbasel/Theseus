using System.Text;
using System.Windows.Documents;
using Theseus.Model.Markdown;

namespace Theseus.App.Markdown;

/// <summary>The words of a drawn document, found whatever they are drawn in and however their lines break.</summary>
public sealed class DrawnText
{
    private readonly FlowDocument _document;
    private readonly List<(TextPointer Run, int At)> _places = [];
    private readonly string _letters;

    /// <summary>Reads a document as it is drawn now.</summary>
    public DrawnText(FlowDocument document)
    {
        _document = document ?? throw new ArgumentNullException(nameof(document));
        StringBuilder letters = new();

        for (TextPointer? at = document.ContentStart; at is not null; at = at.GetNextContextPosition(LogicalDirection.Forward))
        {
            if (at.GetPointerContext(LogicalDirection.Forward) != TextPointerContext.Text)
            {
                continue;
            }

            string run = at.GetTextInRun(LogicalDirection.Forward);

            for (int index = 0; index < run.Length; index++)
            {
                if (!char.IsWhiteSpace(run[index]))
                {
                    letters.Append(run[index]);
                    _places.Add((at, index));
                }
            }
        }

        _letters = letters.ToString();
    }

    /// <summary>Where a passage is, looked for under its heading first; null when its words are nowhere.</summary>
    public TextRange? Find(string passage, string heading)
    {
        string wanted = Letters(passage);

        if (wanted.Length == 0)
        {
            return null;
        }

        int under = HeadingOf(heading) is { } named ? _places.FindIndex(place => place.Run.CompareTo(named.ContentStart) >= 0) : -1;
        int at = under < 0 ? -1 : _letters.IndexOf(wanted, under, StringComparison.Ordinal);
        at = at < 0 ? _letters.IndexOf(wanted, StringComparison.Ordinal) : at;

        return at < 0 ? null : new TextRange(Place(at, 0), Place(at + wanted.Length - 1, 1));
    }

    /// <summary>The heading with these words, or null.</summary>
    public Paragraph? HeadingOf(string heading) =>
        heading.Length == 0 ? null : Headings().FirstOrDefault(each => Letters(WordsOf(each)) == Letters(heading));

    /// <summary>The words of the heading a place is under, itself included, or nothing.</summary>
    public string HeadingAt(TextPointer place) =>
        Headings().LastOrDefault(each => each.ContentStart.CompareTo(place) <= 0) is { } heading ? WordsOf(heading) : string.Empty;

    /// <summary>The words between two places, a line for each paragraph, without the marks a list draws.</summary>
    public string Between(TextPointer from, TextPointer to)
    {
        StringBuilder words = new();

        for (TextPointer? at = from; at is not null && at.CompareTo(to) < 0; at = at.GetNextContextPosition(LogicalDirection.Forward))
        {
            switch (at.GetPointerContext(LogicalDirection.Forward))
            {
                case TextPointerContext.Text:
                    string run = at.GetTextInRun(LogicalDirection.Forward);
                    words.Append(run, 0, Math.Min(run.Length, at.GetOffsetToPosition(to)));

                    break;
                case TextPointerContext.ElementEnd when at.Parent is Paragraph:
                    words.Append('\n');

                    break;
                default:
                    break;
            }
        }

        return words.ToString().Trim();
    }

    private string WordsOf(Paragraph paragraph) => Between(paragraph.ContentStart, paragraph.ContentEnd);

    private IEnumerable<Paragraph> Headings() => _document.Blocks.OfType<Paragraph>().Where(each => each.Tag is MarkdownBlockKind.Heading);

    private TextPointer Place(int letter, int past) => _places[letter].Run.GetPositionAtOffset(_places[letter].At + past) ?? _document.ContentEnd;

    private static string Letters(string words) => string.Concat(words.Where(letter => !char.IsWhiteSpace(letter)));
}
