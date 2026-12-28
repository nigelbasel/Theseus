using System.Text.RegularExpressions;

namespace Theseus.Model.Projects;

/// <summary>Tests written in C# with NUnit, xUnit or MSTest, with plain, fluent or mock assertions.</summary>
public sealed partial class CSharpTests : TestLanguage
{
    /// <inheritdoc />
    public override bool Writes(string path) => path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc />
    public override WrittenTests Read(string source)
    {
        CSharpCode code = new(source);
        List<WrittenTest> tests = [];
        List<TestAssertion> shared = [];
        List<(string Name, int End, bool IsSkipped)> classes = [];
        int sharedFrom = 0;
        int at = 0;

        while (NextMember(code, at) is { } member)
        {
            classes.RemoveAll(each => each.End <= member.Start);

            if (member.IsType)
            {
                bool isSkipped = classes.Any(each => each.IsSkipped) || Skips().IsMatch(member.Attributes);
                classes.Add((member.Name, code.Close(member.Body), isSkipped));
                at = member.Body;

                continue;
            }

            if (!IsTest().IsMatch(member.Attributes))
            {
                at = member.Body;

                continue;
            }

            int end = EndOfBody(code, member.Body);
            shared.AddRange(AssertionsIn(code, sharedFrom, member.Start));
            tests.Add(new WrittenTest(string.Join('.', classes.Select(each => each.Name).Append(member.Name)),
                [.. Rows(member.Attributes), .. AssertionsIn(code, member.Body, end)],
                classes.Any(each => each.IsSkipped) || Skips().IsMatch(member.Attributes) || StopsItself().IsMatch(code.Shape[member.Body..end]),
                code.Code[member.Body..end]));
            sharedFrom = end;
            at = Math.Max(end - 1, member.Body);
        }

        shared.AddRange(AssertionsIn(code, sharedFrom, code.Shape.Length));

        return new WrittenTests(tests, shared);
    }

    private static IEnumerable<TestAssertion> Rows(string attributes) =>
        attributes.Split('\n').Where(attribute => IsRow().IsMatch(attribute)).Select(attribute => new TestAssertion($"[{Unnamed(attribute)}]"));

    // Skipping a row is found as a skip, so the row itself reads as it did.
    private static string Unnamed(string row) => RowSkip().Replace(row, string.Empty);

    private IReadOnlyList<TestAssertion> AssertionsIn(TestCode code, int from, int to) => Assertions(code, from, to,
        (start, end) => Plain().Matches(code.Shape[start..end]).Select(match => start + match.Index)
            .Concat(Fluent().Matches(code.Shape[start..end]).Select(match => StartOfStatement(code, start, start + match.Index))),
        start => EndOfStatement(code, start));

    private static int StartOfStatement(TestCode code, int from, int at)
    {
        int depth = 0;
        int start = at;

        while (start > from)
        {
            char before = code.Shape[start - 1];
            depth += before is ')' or ']' ? 1 : before is '(' or '[' ? -1 : 0;

            if (depth < 0 || (depth == 0 && before is ';' or '{' or '}') || (depth == 0 && before == '>' && start > from + 1 && code.Shape[start - 2] == '='))
            {
                break;
            }

            start--;
        }

        return Math.Min(code.SkipSpace(start), at);
    }

    private static int EndOfStatement(TestCode code, int start)
    {
        int at = start;

        while (at < code.Shape.Length)
        {
            if (code.Shape[at] is '(' or '[' or '{')
            {
                at = code.Close(at);
            }
            else if (code.Shape[at] is ';' or ')' or ']' or '}' or ',')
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

    private static int EndOfBody(TestCode code, int body) => code.Shape[body] == '{' ? code.Close(body) : EndOfStatement(code, body);

    // The next type, or method with attributes, after the bracket or semicolon that ends what is before it. A method without any is shared code, read with what is around it.
    private static Member? NextMember(TestCode code, int from)
    {
        foreach (Match match in MemberStart().Matches(code.Shape, from))
        {
            int at = code.SkipSpace(match.Index + match.Groups["before"].Length);
            int start = at;
            List<string> attributes = [];

            while (at < code.Shape.Length && code.Shape[at] == '[')
            {
                int end = code.Close(at);
                attributes.AddRange(Each(code, at + 1, end - 1));
                at = code.SkipSpace(end);
            }

            if (Declaration().Match(code.Shape, at) is { Success: true } declared && declared.Index == at)
            {
                bool isType = declared.Groups["type"].Success;
                int opened = declared.Index + declared.Length;
                int body = isType ? TypeBody(code, opened) : Body(code, opened - 1);

                if (body >= 0 && body < code.Shape.Length && (isType || attributes.Count > 0))
                {
                    return new Member(declared.Groups["name"].Value, string.Join('\n', attributes), isType, start, body);
                }
            }
        }

        return null;
    }

    // A type may have no body, as a record often has not: the next bracket is then another member's.
    private static int TypeBody(TestCode code, int from)
    {
        int at = from;

        while (at < code.Shape.Length && code.Shape[at] is not ('{' or ';'))
        {
            at = code.Shape[at] is '(' or '[' ? code.Close(at) : at + 1;
        }

        return at < code.Shape.Length && code.Shape[at] == '{' ? at : -1;
    }

    private static int Body(TestCode code, int parameters)
    {
        int at = code.SkipSpace(code.Close(parameters));

        while (at < code.Shape.Length && code.Shape[at] is not ('{' or ';'))
        {
            if (code.Shape[at] == '=' && at + 1 < code.Shape.Length && code.Shape[at + 1] == '>')
            {
                return code.SkipSpace(at + 2);
            }

            at++;
        }

        return at < code.Shape.Length && code.Shape[at] == '{' ? at : -1;
    }

    // The attributes in one pair of brackets, split where a comma is outside any other.
    private static IEnumerable<string> Each(TestCode code, int from, int to)
    {
        int start = from;
        int at = from;

        while (at < to)
        {
            if (code.Shape[at] is '(' or '[' or '{')
            {
                at = code.Close(at);

                continue;
            }

            if (code.Shape[at] == ',')
            {
                yield return OneLine(code.Code[start..at]);
                start = at + 1;
            }

            at++;
        }

        yield return OneLine(code.Code[start..Math.Max(start, to)]);
    }

    private static string OneLine(string attribute) => attribute.ReplaceLineEndings(" ").Trim();

    private sealed record Member(string Name, string Attributes, bool IsType, int Start, int Body);

    [GeneratedRegex(@"(?<before>^|[;{}])(?=\s*(?:\[|(?:(?:public|internal|private|protected|static|sealed|abstract|partial|file|readonly)\s+)*(?:class|record|struct)\s))")]
    private static partial Regex MemberStart();

    [GeneratedRegex(@"(?:(?:public|internal|private|protected|static|sealed|abstract|partial|file|readonly)\s+)*(?<type>class|record\s+struct|record\s+class|record|struct)\s+(?<name>\w+)|[\w<>\[\]?,.\s()]*?\b(?<name>\w+)\s*(?:<[^>(]*>)?\s*\(")]
    private static partial Regex Declaration();

    [GeneratedRegex(@"^(?:\w+\.)*(?:Test|TestCase|TestCaseSource|Theory|Fact|TestMethod|DataTestMethod|\w+(?:Fact|Theory))(?:Attribute)?\s*(?:\(|<|$)", RegexOptions.Multiline)]
    private static partial Regex IsTest();

    [GeneratedRegex(@"^(?:\w+\.)*(?:TestCase|InlineData|DataRow)(?:Attribute)?\s*(?:\(|<)")]
    private static partial Regex IsRow();

    [GeneratedRegex(@"^(?:\w+\.)*(?:Ignore|Explicit)(?:Attribute)?\s*(?:\(|$)|\b(?:Skip|Ignore|IgnoreReason|Explicit|IgnoreMessage)\s*=(?!=)", RegexOptions.Multiline)]
    private static partial Regex Skips();

    [GeneratedRegex(@",\s*(?:Skip|Ignore|IgnoreReason|Explicit|IgnoreMessage|Reason)\s*=\s*(?:""[^""]*""|\w+)")]
    private static partial Regex RowSkip();

    [GeneratedRegex(@"\bAssert\s*\.\s*(?:Ignore|Inconclusive|Skip)\s*\(")]
    private static partial Regex StopsItself();

    [GeneratedRegex(@"(?:\bawait\s+)?\b\w*Assert\s*\.\s*(?!Multiple|EnterMultipleScope|Ignore\b|Inconclusive\b|Skip\b)\w+\s*(?=[(<])")]
    private static partial Regex Plain();

    [GeneratedRegex(@"\.\s*(?:Should\w*|Verify\w*|Received\w*|DidNotReceive\w*|MustHaveHappened\w*|MustNotHaveHappened)\s*(?=[(<])")]
    private static partial Regex Fluent();
}
