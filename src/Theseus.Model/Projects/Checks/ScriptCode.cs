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
        int at = 0;

        while (at < source.Length)
        {
            if (EndOfComment(source, at) is { } endOfComment)
            {
                at = Blank(at, endOfComment, isComment: true);
            }
            else if (EndOfText(source, at) is { } endOfText)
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
        UnreadBecause ??= WhyNotClosed();
    }

    /// <summary>The source without its comments.</summary>
    public string Code { get; }

    /// <summary>The source without its comments and the contents of its strings, so its brackets are its own.</summary>
    public string Shape { get; }

    /// <summary>Why the source made no sense, as when its brackets do not match, or null when it did.</summary>
    public string? UnreadBecause { get; private set; }

    /// <summary>Part of the source.</summary>
    public CodeText Between(int from, int to) => Between(from, to, []);

    /// <summary>Part of the source, with parts of that left out.</summary>
    public CodeText Between(int from, int to, IReadOnlyList<(int From, int To)> apart) => new(Pieces(from, to, apart));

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

    private static bool IsPair(char open, char close) => (open, close) is ('(', ')') or ('[', ']') or ('{', '}');

    private int LineOf(int at) => _code.AsSpan(0, at).Count('\n') + 1;

    private int? EndOfComment(string source, int at)
    {
        if (Starts(source, at, "//"))
        {
            int end = source.IndexOf('\n', at);

            return end < 0 ? source.Length : end;
        }

        if (!Starts(source, at, "/*"))
        {
            return null;
        }

        int close = source.IndexOf("*/", at + 2, StringComparison.Ordinal);

        return close < 0 ? Unended(source, at, "comment") : close + 2;
    }

    private int? EndOfText(string source, int at) => source[at] switch
    {
        '"' or '\'' => EndOfQuoted(source, at),
        '`' => EndOfTemplate(source, at),
        '/' when StartsExpression(source, at) => EndOfExpression(source, at),
        _ => null,
    };

    private int Unended(string source, int at, string what)
    {
        UnreadBecause ??= $"the {what} on line {LineOf(at)} does not end";

        return source.Length;
    }

    // A quote with no other on its line is an apostrophe in the text of a page.
    private static int? EndOfQuoted(string source, int open)
    {
        for (int at = open + 1; at < source.Length; at++)
        {
            if (source[at] == '\\')
            {
                at += Starts(source, at + 1, "\r\n") ? 2 : 1;
            }
            else if (source[at] == source[open])
            {
                return at + 1;
            }
            else if (source[at] == '\n')
            {
                return null;
            }
        }

        return null;
    }

    private int EndOfTemplate(string source, int open)
    {
        int at = open + 1;

        while (at < source.Length)
        {
            if (source[at] == '\\')
            {
                at += 2;
            }
            else if (source[at] == '`')
            {
                return at + 1;
            }
            else
            {
                at = Starts(source, at, "${") ? EndOfHole(source, at + 1) : at + 1;
            }
        }

        return Unended(source, open, "template");
    }

    // A hole in a template holds code, which may hold templates of its own.
    private int EndOfHole(string source, int open)
    {
        int depth = 0;
        int at = open;

        while (at < source.Length)
        {
            if ((EndOfComment(source, at) ?? EndOfText(source, at)) is { } end)
            {
                at = end;

                continue;
            }

            depth += source[at] == '{' ? 1 : source[at] == '}' ? -1 : 0;
            at++;

            if (depth == 0)
            {
                return at;
            }
        }

        return source.Length;
    }

    // A slash after a value divides; after anything else it opens a regular expression.
    private bool StartsExpression(string source, int at)
    {
        ReadOnlySpan<char> before = source.AsSpan(0, at).TrimEnd(" \t");

        return before.IsEmpty || before[^1] switch
        {
            '(' or ',' or '=' or ':' or '[' or '!' or '&' or '|' or '?' or '{' or ';' or '\n' or '*' or '%' or '~' or '^' => true,
            '}' => !Starts(source, at, "/>"),
            '+' or '-' => before.Length < 2 || before[^2] != before[^1],
            '>' => before.EndsWith("=>"),
            ')' => ClosesACondition(before.Length - 1),
            _ => EndsInAKeyword().IsMatch(before),
        };
    }

    // What follows the brackets of an if or a loop is a statement, not the rest of a sum.
    private bool ClosesACondition(int close)
    {
        int depth = 0;

        for (int at = close; at >= 0; at--)
        {
            depth += _shape[at] == ')' ? 1 : _shape[at] == '(' ? -1 : 0;

            if (depth == 0)
            {
                return EndsInACondition().IsMatch(_shape.AsSpan(0, at).TrimEnd());
            }
        }

        return false;
    }

    [GeneratedRegex(@"(?<![\w$.])(?:return|typeof|case|throw|else|do|await|yield|void|delete)$", RegexOptions.RightToLeft)]
    private static partial Regex EndsInAKeyword();

    [GeneratedRegex(@"(?<![\w$.])(?:if|while|for|with)$", RegexOptions.RightToLeft)]
    private static partial Regex EndsInACondition();

    private static int? EndOfExpression(string source, int open)
    {
        bool inSet = false;

        for (int at = open + 1; at < source.Length && source[at] != '\n'; at++)
        {
            if (source[at] == '\\')
            {
                at++;
            }
            else if (source[at] is '[' or ']')
            {
                inSet = source[at] == '[';
            }
            else if (source[at] == '/' && !inSet)
            {
                return at + 1;
            }
        }

        return null;
    }

    private static bool Starts(string source, int at, string with) => string.CompareOrdinal(source, at, with, 0, with.Length) == 0;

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
