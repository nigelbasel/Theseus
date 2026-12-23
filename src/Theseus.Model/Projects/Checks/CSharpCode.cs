namespace Theseus.Model.Projects;

/// <summary>C# source, with its verbatim, interpolated and raw strings known for strings.</summary>
public sealed class CSharpCode(string source) : TestCode(source)
{
    /// <inheritdoc />
    protected override int? EndOfText(string source, int at)
    {
        if (source[at] == '\'')
        {
            return EndOfEscaped(source, at);
        }

        int quote = at;

        while (quote < source.Length && source[quote] is '$' or '@')
        {
            quote++;
        }

        if (quote >= source.Length || source[quote] != '"')
        {
            return null;
        }

        string before = source[at..quote];
        int quotes = source.AsSpan(quote).IndexOfAnyExcept('"') is var run and >= 0 ? run : source.Length - quote;

        if (quotes >= 3)
        {
            int end = source.IndexOf(new string('"', quotes), quote + quotes, StringComparison.Ordinal);

            return end < 0 ? source.Length : end + quotes;
        }

        return EndOfQuoted(source, quote, before.Contains('@', StringComparison.Ordinal), before.Contains('$', StringComparison.Ordinal));
    }

    // The line a raw string closes on says how far the others are indented.
    /// <inheritdoc />
    protected override int IndentOf(string source, int from, int to)
    {
        string text = source[from..to];
        int lastLine = text.LastIndexOf('\n') + 1;

        return lastLine > 0 && text.TrimStart('$').StartsWith("\"\"\"", StringComparison.Ordinal)
            ? Math.Max(0, text.AsSpan(lastLine).IndexOfAnyExcept(' ', '\t'))
            : 0;
    }

    private int EndOfQuoted(string source, int quote, bool isVerbatim, bool isInterpolated)
    {
        int at = quote + 1;

        while (at < source.Length)
        {
            char next = source[at];

            if (isInterpolated && next == '{')
            {
                at = Starts(source, at, "{{") ? at + 2 : EndOfHole(source, at);
            }
            else if (!isVerbatim && next == '\\')
            {
                at += 2;
            }
            else if (isVerbatim && Starts(source, at, "\"\""))
            {
                at += 2;
            }
            else if (next == '"' || (!isVerbatim && next == '\n'))
            {
                return at + 1;
            }
            else
            {
                at++;
            }
        }

        return source.Length;
    }

    // A hole in an interpolated string holds code, which may hold strings of its own.
    private int EndOfHole(string source, int open)
    {
        int depth = 0;
        int at = open;

        while (at < source.Length)
        {
            if (at > open && EndOfText(source, at) is { } end)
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
}
