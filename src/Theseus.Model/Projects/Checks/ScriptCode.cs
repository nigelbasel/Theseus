using System.Text.RegularExpressions;

namespace Theseus.Model.Projects;

/// <summary>
/// JavaScript or TypeScript source with its comments blanked out, and again with its strings, templates and regular
/// expressions blanked out too, each as long as the source, so a place found in one is the same place in the others.
/// </summary>
public sealed partial class ScriptCode
{
    private readonly char[] _code;
    private readonly char[] _shape;
    private readonly bool[] _isText;

    /// <summary>Reads source.</summary>
    public ScriptCode(string source)
    {
        ArgumentNullException.ThrowIfNull(source);

        _code = source.ToCharArray();
        _shape = source.ToCharArray();
        _isText = new bool[source.Length];
        ScriptText text = new(source, _shape);
        int at = 0;

        while (at < source.Length)
        {
            if (text.EndOfComment(at) is { } endOfComment)
            {
                at = Blank(at, endOfComment, isComment: true);
            }
            else if (text.EndOfText(at) is { } endOfText)
            {
                at = Blank(at, endOfText, isComment: false);
            }
            else
            {
                at++;
            }
        }

        Code = new string(_code);
        Shape = new string(_shape);
        UnreadBecause = text.Unended is { } unended ? $"the {unended.What} on line {LineOf(unended.At)} does not end" : WhyNotClosed();
    }

    /// <summary>The source without its comments.</summary>
    public string Code { get; }

    /// <summary>The source without its comments and the contents of its strings, so its brackets are its own.</summary>
    public string Shape { get; }

    /// <summary>Why the source made no sense, as when its brackets do not match, or null when it did.</summary>
    public string? UnreadBecause { get; }

    /// <summary>Part of the source.</summary>
    public CodeText Between(int from, int to) => Between(from, to, []);

    /// <summary>Part of the source, with parts of that left out.</summary>
    public CodeText Between(int from, int to, IReadOnlyList<(int From, int To)> apart) => new(Pieces(from, to, apart));

    /// <summary>Every name outside some parts of the source; one asked of an object, as in page.open(), starts with a dot.</summary>
    public IEnumerable<string> NamesOutside(IReadOnlyList<(int Start, int End)> parts)
    {
        int at = 0;

        foreach ((int start, int end) in parts.Append((Shape.Length, Shape.Length)).OrderBy(part => part.Item1))
        {
            foreach (Match name in Name().Matches(Shape[at..Math.Max(at, start)]))
            {
                yield return string.Concat(name.Value.Where(letter => !char.IsWhiteSpace(letter)));
            }

            at = Math.Max(at, end);
        }
    }

    /// <summary>Just past the bracket that closes the one at a place, or the end when none does.</summary>
    public int Close(int open)
    {
        int depth = 0;

        for (int at = open; at < Shape.Length; at++)
        {
            if (Shape[at] is '(' or '[' or '{')
            {
                depth++;
            }
            else if (Shape[at] is ')' or ']' or '}' && --depth == 0)
            {
                return at + 1;
            }
        }

        return Shape.Length;
    }

    /// <summary>The first place from one that is not white space.</summary>
    public int SkipSpace(int from)
    {
        int at = from;

        while (at < Shape.Length && char.IsWhiteSpace(Shape[at]))
        {
            at++;
        }

        return at;
    }

    private IEnumerable<CodePiece> Pieces(int from, int to, IReadOnlyList<(int From, int To)> apart)
    {
        bool isSpaced = false;

        for (int at = from; at < to; at++)
        {
            if (apart.FirstOrDefault(part => part.From == at) is { To: > 0 } left)
            {
                at = left.To - 1;
            }
            else if (!_isText[at] && char.IsWhiteSpace(_code[at]))
            {
                isSpaced = true;
            }
            else if (_code[at] != '\r')
            {
                yield return new CodePiece(_code[at] == '\n' ? "\\n" : _code[at].ToString(), isSpaced);
                isSpaced = false;
            }
        }
    }

    private string? WhyNotClosed()
    {
        Stack<int> open = [];

        for (int at = 0; at < Shape.Length; at++)
        {
            if (Shape[at] is '(' or '[' or '{')
            {
                open.Push(at);
            }
            else if (Shape[at] is ')' or ']' or '}' && (!open.TryPop(out int opened) || !IsPair(Shape[opened], Shape[at])))
            {
                return $"a bracket on line {LineOf(at)} closes none";
            }
        }

        return open.TryPop(out int left) ? $"a bracket on line {LineOf(left)} is not closed" : null;
    }

    [GeneratedRegex(@"(?:(?<!\.\.)\.\s*)?[\w$]+")]
    private static partial Regex Name();

    private static bool IsPair(char open, char close) => (open, close) is ('(', ')') or ('[', ']') or ('{', '}');

    private int LineOf(int at) => _code.AsSpan(0, at).Count('\n') + 1;

    // The quotes stay, so a string is still seen to be one.
    private int Blank(int from, int to, bool isComment)
    {
        for (int at = from; at < to; at++)
        {
            _isText[at] = !isComment;

            if (_shape[at] is not ('\n' or '\r') && (isComment || (at > from && at < to - 1)))
            {
                _shape[at] = ' ';
                _code[at] = isComment ? ' ' : _code[at];
            }
        }

        return to;
    }
}
