using System.Text;

namespace Theseus.Model.Projects;

/// <summary>
/// Source text with its comments blanked out, and again with its strings blanked out too, each as long as the text as it was
/// written, so a place found in one is the same place in the others.
/// </summary>
public abstract class TestCode
{
    private readonly char[] _code;
    private readonly char[] _shape;
    private readonly bool[] _isText;
    private readonly bool[] _isIndent;

    /// <summary>Reads source text.</summary>
    protected TestCode(string source)
    {
        ArgumentNullException.ThrowIfNull(source);

        _code = source.ToCharArray();
        _shape = source.ToCharArray();
        _isText = new bool[source.Length];
        _isIndent = new bool[source.Length];
        int at = 0;

        while (at < source.Length)
        {
            if (Starts(source, at, "//"))
            {
                at = Blank(at, EndOf(source, at, "\n"), alsoFromCode: true);
            }
            else if (Starts(source, at, "/*"))
            {
                int end = source.IndexOf("*/", at + 2, StringComparison.Ordinal);
                at = Blank(at, end < 0 ? source.Length : end + 2, alsoFromCode: true);
            }
            else if (EndOfText(source, at) is { } endOfText && endOfText > at)
            {
                MarkText(at, endOfText, IndentOf(source, at, endOfText));
                at = Blank(at, endOfText, alsoFromCode: false);
            }
            else
            {
                at++;
            }
        }

        Code = new string(_code);
        Shape = new string(_shape);
    }

    /// <summary>The source without its comments.</summary>
    public string Code { get; }

    /// <summary>The source without its comments and the contents of its strings, so its brackets are its own.</summary>
    public string Shape { get; }

    /// <summary>Part of the source on one line, with the spaces in its strings as they were written.</summary>
    public string OnOneLine(int from, int to) => Written(from, to, (_, _) => true);

    /// <summary>Part of the source however it was laid out, with the spaces in its strings as they were written.</summary>
    public string WithoutLayout(int from, int to) => Written(from, to, (before, after) => IsOfAWord(before) && IsOfAWord(after));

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

    /// <summary>Where a string or a character that starts at a place ends, or null when none starts there.</summary>
    protected abstract int? EndOfText(string source, int at);

    /// <summary>How far each line of a string is indented without that being part of what it says.</summary>
    protected virtual int IndentOf(string source, int from, int to) => 0;

    /// <summary>Whether the source has these characters at a place.</summary>
    protected bool Starts(string source, int at, string with) => string.CompareOrdinal(source, at, with, 0, with.Length) == 0;

    /// <summary>Just past the closing quote of a string whose backslashes escape, or the end of the source.</summary>
    protected int EndOfEscaped(string source, int open)
    {
        for (int at = open + 1; at < source.Length; at++)
        {
            if (source[at] == '\\')
            {
                at++;
            }
            else if (source[at] == source[open] || source[at] == '\n')
            {
                return at + 1;
            }
        }

        return source.Length;
    }

    private static int EndOf(string source, int from, string mark)
    {
        int end = source.IndexOf(mark, from, StringComparison.Ordinal);

        return end < 0 ? source.Length : end;
    }

    private static bool IsOfAWord(char character) => char.IsLetterOrDigit(character) || character == '_';

    private string Written(int from, int to, Func<char, char, bool> isSpaceKept)
    {
        StringBuilder written = new();
        bool isSpaced = false;

        for (int at = from; at < to; at++)
        {
            if (_isIndent[at] || (_isText[at] && _code[at] == '\r'))
            {
                continue;
            }

            if (!_isText[at] && char.IsWhiteSpace(_code[at]))
            {
                isSpaced = true;

                continue;
            }

            if (isSpaced && written.Length > 0 && isSpaceKept(written[^1], _code[at]))
            {
                written.Append(' ');
            }

            isSpaced = false;
            written.Append(_code[at] == '\n' ? "\\n" : _code[at].ToString());
        }

        return written.ToString();
    }

    private void MarkText(int from, int to, int indent)
    {
        int column = indent;

        for (int at = from; at < to; at++)
        {
            _isText[at] = true;
            _isIndent[at] = column < indent && _code[at] is (' ' or '\t');
            column = _code[at] == '\n' ? 0 : _isIndent[at] ? column + 1 : indent;
        }
    }

    // The quotes stay, so a string is still seen to be one.
    private int Blank(int from, int to, bool alsoFromCode)
    {
        for (int at = from; at < to; at++)
        {
            if (_shape[at] is not ('\n' or '\r') && (alsoFromCode || (at > from && at < to - 1)))
            {
                _shape[at] = ' ';
                _code[at] = alsoFromCode ? ' ' : _code[at];
            }
        }

        return to;
    }
}
