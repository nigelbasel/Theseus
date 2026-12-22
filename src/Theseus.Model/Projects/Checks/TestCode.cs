namespace Theseus.Model.Projects;

/// <summary>
/// Source text with its comments blanked out, and again with its strings blanked out too, each as long as the text as it was
/// written, so a place found in one is the same place in the others.
/// </summary>
public abstract class TestCode
{
    private readonly char[] _code;
    private readonly char[] _shape;

    /// <summary>Reads source text.</summary>
    protected TestCode(string source)
    {
        ArgumentNullException.ThrowIfNull(source);

        _code = source.ToCharArray();
        _shape = source.ToCharArray();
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
