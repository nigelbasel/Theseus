using System.Text.RegularExpressions;

namespace Theseus.Model.Projects;

/// <summary>Tells a slash that opens a regular expression in JavaScript or TypeScript source from one that divides.</summary>
/// <param name="source">The source.</param>
/// <param name="shape">The source with the strings and comments before the slash blanked out.</param>
internal sealed partial class ScriptSlash(string source, char[] shape)
{
    /// <summary>Just past the regular expression a slash opens, or null when it opens none.</summary>
    public int? EndOfExpression(int open)
    {
        if (!OpensExpression(open))
        {
            return null;
        }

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

    // A slash after a value divides; after anything else it opens a regular expression.
    private bool OpensExpression(int at)
    {
        ReadOnlySpan<char> before = source.AsSpan(0, at).TrimEnd(" \t");

        return before.IsEmpty || before[^1] switch
        {
            '(' or ',' or '=' or ':' or '[' or '!' or '&' or '|' or '?' or '{' or ';' or '\n' or '*' or '%' or '~' or '^' => true,
            '}' => !source.AsSpan(at).StartsWith("/>"),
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
            depth += shape[at] == ')' ? 1 : shape[at] == '(' ? -1 : 0;

            if (depth == 0)
            {
                return EndsInACondition().IsMatch(shape.AsSpan(0, at).TrimEnd());
            }
        }

        return false;
    }

    [GeneratedRegex(@"(?<![\w$.])(?:return|typeof|case|throw|else|do|await|yield|void|delete)$", RegexOptions.RightToLeft)]
    private static partial Regex EndsInAKeyword();

    [GeneratedRegex(@"(?<![\w$.])(?:if|while|for|with)$", RegexOptions.RightToLeft)]
    private static partial Regex EndsInACondition();
}
