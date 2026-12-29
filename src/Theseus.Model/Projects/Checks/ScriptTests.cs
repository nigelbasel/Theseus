using System.Text.RegularExpressions;

namespace Theseus.Model.Projects;

/// <summary>Tests written in JavaScript or TypeScript with jest or vitest.</summary>
public sealed partial class ScriptTests : ITestLanguage
{
    /// <inheritdoc />
    public bool Writes(string path) => Extension().IsMatch(path);

    /// <inheritdoc />
    public WrittenTests Read(string source)
    {
        ScriptCode code = new(source);

        if (code.UnreadBecause is { } why)
        {
            return new WrittenTests(why);
        }

        List<Block> blocks = [.. Opening().Matches(code.Shape).Select(match => BlockAt(code, match)).OfType<Block>()];
        bool someRunAlone = blocks.Any(block => block.IsAlone);
        List<WrittenTest> tests = [];
        List<TestAssertion> shared = [];
        List<(int Start, int End)> groups = [.. blocks.Where(block => block.IsGroup).Select(block => (block.Start, block.End))];
        ScriptStops stops = new(code);
        ScriptSharedCode common = new(code, at => blocks.Any(block => !block.IsGroup && block.Start <= at && at < block.End));
        int sharedFrom = 0;

        foreach (Block test in blocks.Where(block => !block.IsGroup))
        {
            List<Block> around = [.. blocks.Where(block => block.IsGroup && block.Start < test.Start && block.End >= test.End)];
            bool isLeftOut = someRunAlone && !test.IsAlone && !around.Any(block => block.IsAlone);
            shared.AddRange(AssertionsIn(code, sharedFrom, Math.Max(sharedFrom, test.Start)));
            SharedReach reach = common.ReachedBy(test.Start, test.End, groups);
            tests.Add(new WrittenTest(string.Join(" > ", around.Append(test).Select(block => block.Name)), AssertionsIn(code, test.Start, test.End),
                test.IsSkipped || around.Any(block => block.IsSkipped) || isLeftOut, code.Between(test.Body, test.End).Key)
            {
                SkippedParts = [.. around.Append(test).Where(block => block.MayBeSkipped).Select(_ => "a condition"), .. stops.In(test.Body, test.End)],
                SharedStops = [.. reach.Stops.Except(stops.In(test.Body, test.End))],
                Names = reach.Names,
            });
            sharedFrom = Math.Max(sharedFrom, test.End);
        }

        shared.AddRange(AssertionsIn(code, sharedFrom, code.Shape.Length));

        return new WrittenTests(tests, shared) { Helpers = common.Helpers, StopsElsewhere = common.StopsElsewhere };
    }

    private static Block? BlockAt(ScriptCode code, Match match)
    {
        int open = match.Index + match.Length - 1;
        string how = match.Groups["how"].Value;

        // A table of rows, or a condition, comes in brackets of its own before the ones that hold the test.
        if (Table().IsMatch(how))
        {
            open = code.SkipSpace(code.Close(open));
        }

        if (open >= code.Shape.Length || code.Shape[open] != '(')
        {
            return null;
        }

        int name = code.SkipSpace(open + 1);
        int end = code.Close(open);
        string said = name < end && code.Shape[name] is '"' or '\'' or '`' ? Quoted().Match(code.Code, name).Groups["text"].Value : string.Empty;
        string word = match.Groups["word"].Value;

        return new Block(said, word.EndsWith("describe", StringComparison.Ordinal) || word == "suite", match.Index, Math.Min(name + said.Length + 2, end), end,
            word.StartsWith('x') || Skip().IsMatch(how), word.StartsWith('f') || how.Contains(".only", StringComparison.Ordinal), MaySkip().IsMatch(how));
    }

    // One inside another is an assertion of its own, and no part of that other.
    private static List<TestAssertion> AssertionsIn(ScriptCode code, int from, int to)
    {
        List<(int From, int To)> all = [.. Expected().Matches(code.Shape[from..to]).Select(match => from + match.Index)
            .Select(start => (start, Math.Min(EndOfChain(code, start), to)))];

        return [.. all.Select(each => new TestAssertion(code.Between(each.From, each.To,
            [.. all.Where(other => other.From > each.From && other.To <= each.To)])))];
    }

    // A chain goes on over a line break when the next line starts with a dot.
    private static int EndOfChain(ScriptCode code, int start)
    {
        int at = start;

        while (at < code.Shape.Length)
        {
            char next = code.Shape[at];

            if (next is '(' or '[' or '{')
            {
                at = code.Close(at);
            }
            else if (next is ';' or ')' or ']' or '}' or ',' || (next == '\n' && !Continues(code, at)))
            {
                return at;
            }
            else
            {
                at++;
            }
        }

        return at;
    }

    private static bool Continues(ScriptCode code, int at) => code.SkipSpace(at) is var next && next < code.Shape.Length && code.Shape[next] == '.';

    private sealed record Block(string Name, bool IsGroup, int Start, int Body, int End, bool IsSkipped, bool IsAlone, bool MayBeSkipped);

    [GeneratedRegex(@"\.(?:[cm]?[jt]s|[jt]sx)$", RegexOptions.IgnoreCase)]
    private static partial Regex Extension();

    [GeneratedRegex(@"(?<![\w.$])(?<word>it|test|specify|xit|xtest|fit|describe|xdescribe|fdescribe|suite)(?<how>(?:\s*\.\s*\w+)*)\s*\(")]
    private static partial Regex Opening();

    [GeneratedRegex(@"\.\s*(?:each|for|skipIf|runIf)\s*$")]
    private static partial Regex Table();

    [GeneratedRegex(@"\.\s*(?:skip|todo)\b")]
    private static partial Regex Skip();

    [GeneratedRegex(@"\.\s*(?:skipIf|runIf)\b")]
    private static partial Regex MaySkip();

    [GeneratedRegex(@"\G(?<quote>[""'`])(?<text>(?:\\.|(?!\k<quote>).)*)", RegexOptions.Singleline)]
    private static partial Regex Quoted();

    [GeneratedRegex(@"(?:\bawait\s+)?(?<![\w.$]|function\s+)(?:(?:expect|assert)[A-Z]\w*\s*\(|expect(?:\s*\.\s*(?:soft|poll))?\s*\(|assert(?:\s*\.\s*\w+)?\s*\()")]
    private static partial Regex Expected();
}
