namespace Theseus.Model.Projects;

/// <summary>Finds what in JavaScript or TypeScript source is not code: its comments, strings, templates and regular expressions.</summary>
/// <param name="source">The source.</param>
/// <param name="shape">The source with what was found so far blanked out.</param>
internal sealed class ScriptText(string source, char[] shape)
{
    private readonly ScriptSlash _slash = new(source, shape);

    /// <summary>The first of them that has no end, and where it starts, or null when each has one.</summary>
    public (string What, int At)? Unended { get; private set; }

    /// <summary>Just past the comment that starts at a place, or null when none does.</summary>
    public int? EndOfComment(int at)
    {
        if (Starts(at, "//"))
        {
            int end = source.IndexOf('\n', at);

            return end < 0 ? source.Length : end;
        }

        if (!Starts(at, "/*"))
        {
            return null;
        }

        int close = source.IndexOf("*/", at + 2, StringComparison.Ordinal);

        return close < 0 ? NoEnd(at, "comment") : close + 2;
    }

    /// <summary>Just past the string, template or regular expression that starts at a place, or null when none does.</summary>
    public int? EndOfText(int at) => source[at] switch
    {
        '"' or '\'' => EndOfQuoted(at),
        '`' => EndOfTemplate(at),
        '/' => _slash.EndOfExpression(at),
        _ => null,
    };

    // A quote with no other on its line is an apostrophe in the text of a page.
    private int? EndOfQuoted(int open)
    {
        for (int at = open + 1; at < source.Length; at++)
        {
            if (source[at] == '\\')
            {
                at += Starts(at + 1, "\r\n") ? 2 : 1;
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

    private int EndOfTemplate(int open)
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
                at = Starts(at, "${") ? EndOfHole(at + 1) : at + 1;
            }
        }

        return NoEnd(open, "template");
    }

    // A hole in a template holds code, which may hold templates of its own.
    private int EndOfHole(int open)
    {
        int depth = 0;
        int at = open;

        while (at < source.Length)
        {
            if ((EndOfComment(at) ?? EndOfText(at)) is { } end)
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

    private int NoEnd(int at, string what)
    {
        Unended ??= (what, at);

        return source.Length;
    }

    private bool Starts(int at, string with) => string.CompareOrdinal(source, at, with, 0, with.Length) == 0;
}
