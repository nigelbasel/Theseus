using System.Globalization;
using System.Text.RegularExpressions;

namespace Theseus.Model.Projects;

/// <summary>One assertion as it is written, and how much it demands.</summary>
public sealed partial class TestAssertion
{
    private const int Nothing = 0;
    private const int NotAValue = 1;
    private const int PartOfAValue = 2;
    private const int WholeValue = 3;

    // One argument of a call: a comma within quotes, brackets or type arguments is part of it.
    private const string Argument = @"(?:""(?:[^""\\]|\\.)*""|'(?:[^'\\]|\\.)*'|`(?:[^`\\]|\\.)*`|(?<=\w)<[\w\s.,?<>\[\]]*>(?=\s*[({])|[^(),""'`{}\[\]]|\{(?:[^{}]|\{[^{}]*\})*\}|\[(?:[^\[\]]|\[[^\[\]]*\])*\]|\((?:[^()]|\((?:[^()]|\([^()]*\))*\))*\))*";

    /// <summary>Reads an assertion from its source.</summary>
    public TestAssertion(CodeText code)
    {
        ArgumentNullException.ThrowIfNull(code);

        Text = code.OneLine;
        Key = code.Key;
        Bare = QuotedText().Replace(Text, "\"\"");
        Demand = DemandOf(Bare);
    }

    /// <summary>The assertion on one line.</summary>
    public string Text { get; }

    /// <summary>The assertion however it is laid out, by which it is known to be the same one.</summary>
    public string Key { get; }

    // Without what its strings say, which demands nothing by its words.
    private string Bare { get; }

    private int Demand { get; }

    /// <summary>What it is about: what is expected of it is beside it, before it or after.</summary>
    public string Subject => ExpectedFirst().Match(Text) is { Success: true } second ? second.Groups["subject"].Value.Trim()
        : SubjectOf().Match(Text) is { Success: true } match ? match.Groups["subject"].Value.Trim()
        : Text;

    /// <summary>Whether it passes whatever the code does.</summary>
    public bool ChecksNothing => Demand == Nothing;

    /// <summary>Whether this demands less than the assertion it replaces.</summary>
    public bool IsLooserThan(TestAssertion before)
    {
        ArgumentNullException.ThrowIfNull(before);

        return Demand < before.Demand
               || (Demand == before.Demand
                   && (Count(And(), Bare) < Count(And(), before.Bare) || Count(Or(), Bare) > Count(Or(), before.Bare)
                       || HasWiderBound(before) || HasShorterPart(before)));
    }

    private static int DemandOf(string text)
    {
        if (AlwaysPasses().IsMatch(text))
        {
            return Nothing;
        }

        if (IsNot().IsMatch(text))
        {
            return NotAValue;
        }

        if (IsPart().IsMatch(text))
        {
            return PartOfAValue;
        }

        // A bare condition demands only what the condition itself does.
        return IsCondition().IsMatch(text) && Compares().Match(text) is { Success: true } compared
            ? compared.Value.Contains("!=", StringComparison.Ordinal) ? NotAValue : PartOfAValue
            : WholeValue;
    }

    private bool HasWiderBound(TestAssertion before) =>
        Bounds(LowerBound()).Zip(before.Bounds(LowerBound())).Any(pair => pair.First < pair.Second)
        || Bounds(UpperBound()).Zip(before.Bounds(UpperBound())).Any(pair => pair.First > pair.Second);

    private bool HasShorterPart(TestAssertion before) =>
        Demand == PartOfAValue && Quoted().Match(Text) is { Success: true } now && Quoted().Match(before.Text) is { Success: true } then
        && now.Value.Length < then.Value.Length && then.Groups["text"].Value.Contains(now.Groups["text"].Value, StringComparison.Ordinal);

    private IEnumerable<double> Bounds(Regex bound) => bound.Matches(Bare)
        .Select(match => double.TryParse(match.Groups["number"].Value.Replace("_", string.Empty, StringComparison.Ordinal), NumberStyles.Float,
            CultureInfo.InvariantCulture, out double number) ? number : 0);

    private static int Count(Regex part, string text) => part.Count(text);

    [GeneratedRegex(@"^(?:await\s+)?(?:(?:\w*Assert|assert)(?:\s*\.\s*\w+)?\s*(?:<[^(]*>)?\s*\((?<subject>" + Argument + @")|expect\s*\((?<subject>(?:[^()]|\((?:[^()]|\([^()]*\))*\))*)\)|(?<subject>.+?)\.(?:Should|Verify))")]
    private static partial Regex SubjectOf();

    [GeneratedRegex(@"^(?:await\s+)?(?:\w*Assert\.(?:Are)?(?:Not)?(?:Strict)?(?:Equal|Same|Equivalent)|Assert\.(?:Contains|DoesNotContain|StartsWith|EndsWith|Matches|DoesNotMatch))\s*(?:<[^(]*>)?\s*\(" + Argument + @",(?<subject>" + Argument + @")")]
    private static partial Regex ExpectedFirst();

    [GeneratedRegex(@"\b(?:Assert\.Pass\s*\(|Assert\.(?:That|IsTrue|True)\s*\(\s*true\b|expect\s*\(\s*(?<same>true|1)\s*\)\.to(?:Be|Equal)\s*\(\s*\k<same>\s*\)|assert(?:\.(?:ok|isOk|isTrue))?\s*\(\s*true\b)")]
    private static partial Regex AlwaysPasses();

    [GeneratedRegex(@"\b(?:Is|Does|Has|Contains|Throws)\.(?:Not?|Nothing)\b|\bAssert\.(?:\w*Not\w*|Exists|DoesNotThrow\w*)\s*[(<]|\.Should(?:Not\w*|\(\)\.Not\w*)\s*[(<]|\.not\.|\.to(?:BeDefined|BeTruthy|BeFalsy)\s*\(|\bassert\.(?:not\w*|isNot\w*|doesNot\w*|ok|isOk|exists|isDefined)\s*\(|\bassert\s*\(\s*!?[\w.$]+\s*[,)]")]
    private static partial Regex IsNot();

    [GeneratedRegex(@"\b(?:Is\.(?:GreaterThan|LessThan|AtLeast|AtMost|InRange|InstanceOf|AssignableTo|SubsetOf|SupersetOf|Positive|Negative|AnyOf)|Does\.(?:Contain|StartWith|EndWith|Match|Exist)|Has\.(?:Some|Member|Count\.(?:GreaterThan|LessThan|AtLeast|AtMost))|Contains\.|Throws\.(?:InstanceOf|Exception\b))|\.Within\s*\(|\bAssert\.(?:Contains|StartsWith|EndsWith|Matches|InRange|IsAssignableFrom|IsInstanceOf\w*|Greater\w*|Less\w*|ThrowsAny\w*|Catch\w*)\s*[(<]|\w+Assert\.(?:Contains|StartsWith|EndsWith|IsMatch|IsSubsetOf|Matches)\s*\(|\.Should(?:\(\)\.(?:\w*Contain\w*|StartWith|EndWith|Match\w*|BeGreater\w*|BeLess\w*|BeInRange|BeAssignable\w*|BeCloseTo|BeApproximately|HaveCount(?:Greater|Less)\w*)|(?:\w*Contain\w*|StartWith|EndWith|Match\w*|BeGreater\w*|BeLess\w*|BeInRange|BeAssignable\w*))\s*[(<]|Times\.(?:AtLeast|AtMost|Between)|\.to(?:Contain\w*|Match\w*|BeGreater\w*|BeLess\w*|BeCloseTo|BeInstanceOf|HaveProperty|HaveBeenCalled)\s*\(|\.toThrow\w*\s*\(\s*\)|\b(?:objectContaining|arrayContaining|stringContaining|anything|any)\s*\(|\bassert\.(?:isAbove|isBelow|isAtLeast|isAtMost|include\w*|match|typeOf|instanceOf|property|closeTo|approximately|oneOf|is(?:Number|String|Object|Array|Function|Boolean))\s*\(|\bassert\.throws\s*\((?:[^(),]|\((?:[^()]|\([^()]*\))*\))*\)")]
    private static partial Regex IsPart();

    [GeneratedRegex(@"\bIs\.(?:True|False)\b|\bAssert\.(?:Is)?(?:True|False)\s*\(|^(?:await\s+)?Assert\.That\s*\((?!.*\b(?:Is|Does|Has|Throws|Contains)\.)|\bBe(?:True|False)\s*\(|\.toBe\s*\(\s*(?:true|false)\s*\)|\bassert(?:\.is(?:True|False))?\s*\(")]
    private static partial Regex IsCondition();

    [GeneratedRegex("""(?:@\$?|\$@)"(?:[^"]|"")*"|(?<raw>"{3,}).*?\k<raw>|(?<quote>["'`])(?:\\.|(?!\k<quote>).)*\k<quote>""", RegexOptions.Singleline)]
    private static partial Regex QuotedText();

    [GeneratedRegex(@"!=|(?<![=<>\w])[<>]=?(?![>\w])|\.(?:Contains|StartsWith|EndsWith|Any|includes|some|startsWith|endsWith)\s*\(")]
    private static partial Regex Compares();

    [GeneratedRegex(@"\.And\b|\.and\b|&&")]
    private static partial Regex And();

    [GeneratedRegex(@"\.Or\b|\.or\b|\|\|")]
    private static partial Regex Or();

    [GeneratedRegex(@"(?:GreaterThan(?:OrEqualTo?)?|AtLeast|isAbove|BeGreater\w*|Greater\w*)\s*\((?:[^()]*,)?\s*(?<number>-?[\d_.]+)")]
    private static partial Regex LowerBound();

    [GeneratedRegex(@"(?:LessThan(?:OrEqualTo?)?|AtMost|isBelow|Within|BeLess\w*)\s*\((?:[^()]*,)?\s*(?<number>-?[\d_.]+)")]
    private static partial Regex UpperBound();

    [GeneratedRegex(@"[""'](?<text>[^""']*)[""']\s*\)[^""']*$")]
    private static partial Regex Quoted();
}
