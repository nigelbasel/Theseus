namespace Theseus.Model.Projects;

/// <summary>JavaScript or TypeScript source, with its template strings and regular expressions known for strings.</summary>
public sealed class ScriptCode(string source) : TestCode(source)
{
    /// <inheritdoc />
    protected override int? EndOfText(string source, int at) => source[at] switch
    {
        '"' or '\'' => EndOfEscaped(source, at),
        '`' => EndOfTemplate(source, at),
        '/' when StartsExpression(source, at) => EndOfExpression(source, at),
        _ => null,
    };

    private static int EndOfTemplate(string source, int open)
    {
        for (int at = open + 1; at < source.Length; at++)
        {
            if (source[at] == '\\')
            {
                at++;
            }
            else if (source[at] == '`')
            {
                return at + 1;
            }
        }

        return source.Length;
    }

    // A slash after a value divides; after anything else it opens a regular expression.
    private static bool StartsExpression(string source, int at)
    {
        int before = at - 1;

        while (before >= 0 && source[before] is ' ' or '\t')
        {
            before--;
        }

        return before < 0 || source[before] is '(' or ',' or '=' or ':' or '[' or '!' or '&' or '|' or '?' or '{' or ';' or '\n';
    }

    private static int EndOfExpression(string source, int open)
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

        return open + 1;
    }
}
