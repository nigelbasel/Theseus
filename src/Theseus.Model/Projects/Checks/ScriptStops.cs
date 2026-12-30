using System.Text.RegularExpressions;

namespace Theseus.Model.Projects;

/// <summary>The places in a script where the test that runs them leaves itself out, such as ctx.skip().</summary>
public sealed partial class ScriptStops(ScriptCode code)
{
    /// <summary>Each of them once in part of the script, by the condition round it.</summary>
    public IReadOnlyList<string> In(int from, int to) =>
        [.. Stop().Matches(code.Shape[from..to]).Select(match => $"{ConditionRound(from, from + match.Index)}skip()").Distinct()];

    private string ConditionRound(int from, int at)
    {
        string condition = string.Empty;

        foreach (Match test in Condition().Matches(code.Shape[from..at]))
        {
            int open = from + test.Index + test.Length - 1;
            int body = code.SkipSpace(code.Close(open));

            if (body <= at && at < EndOfStatement(body))
            {
                condition = $"if {code.Between(open, code.Close(open)).Key} ";
            }
        }

        return condition;
    }

    private int EndOfStatement(int from) => code.Shape[from] == '{' ? code.Close(from)
        : code.Shape.IndexOfAny([';', '\n'], from) is var end && end < 0 ? code.Shape.Length : end;

    [GeneratedRegex(@"(?<![\w.$])(?:this|ctx|context|t)\s*\.\s*skip\s*\(")]
    private static partial Regex Stop();

    [GeneratedRegex(@"(?<![\w.$])if\s*\(")]
    private static partial Regex Condition();
}
