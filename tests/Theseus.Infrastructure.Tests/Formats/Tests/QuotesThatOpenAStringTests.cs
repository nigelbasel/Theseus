using Theseus.Infrastructure.Formats.Tests;
using Theseus.Model.Projects;

namespace Theseus.Tests.Formats.Tests;

/// <summary>A string that begins with a quote of its own ends where it ends, so what comes after it is read.</summary>
[TestFixture]
public class QuotesThatOpenAStringTests
{
    private const string Path = "tests/Shop.Tests/BasketTests.cs";

    [TestCase("@\"\"\"a\"\" b\"")]
    [TestCase("$@\"\"\"a\"\" {b}\"")]
    [TestCase("@$\"\"\"a\"\" {b}\"")]
    [TestCase("\"\"\"a \"quoted\" b\"\"\"")]
    [TestCase("$$\"\"\"a {b} {{c}}\"\"\"")]
    public void AnAssertionLoosenedAfterIt_IsFound_InTheSameTestAndInALaterOne(string text)
    {
        string before = Tests("[Test]", $"string text = {text}; Assert.That(one, Is.EqualTo(1));", "Assert.That(two, Is.EqualTo(2));");

        Assert.That(Weakened(before, before.Replace("Is.EqualTo(1)", "Is.Not.Null", StringComparison.Ordinal)), Is.EqualTo(new[] { "BasketTests.First" }));
        Assert.That(Weakened(before, before.Replace("Is.EqualTo(2)", "Is.Not.Null", StringComparison.Ordinal)), Is.EqualTo(new[] { "BasketTests.Second" }));
    }

    [Test]
    public void ARowOfDataThatHoldsOne_IsRead()
    {
        string before = Tests("[TestCase(@\"\"\"a\"\" b\")]\n    [TestCase(\"c\")]", "Assert.That(one, Is.EqualTo(1));", "Assert.That(two, Is.EqualTo(2));");
        string after = before.Replace("[TestCase(@\"\"\"a\"\" b\")]\n", string.Empty, StringComparison.Ordinal);

        TestWeakening found = Compare(before, after).Weakenings.Single();

        Assert.That(found.Test, Is.EqualTo("BasketTests.First"));
        Assert.That(found.What, Is.EqualTo("an assertion was deleted: `[TestCase(@\"\"\"a\"\" b\")]`"));
    }

    private static IEnumerable<string> Weakened(string before, string after) => Compare(before, after).Weakenings.Select(weakening => weakening.Test);

    private static TestComparison Compare(string before, string after) => new TestChanges([new TestFileChange(Path, before, after)], [new CSharpTests()]).Compare();

    private static string Tests(string attributes, string first, string second) =>
        $"public class BasketTests\n{{\n    {attributes}\n    public void First(string b)\n    {{\n        {first}\n    }}\n\n"
        + $"    [Test]\n    public void Second()\n    {{\n        {second}\n    }}\n}}\n";
}
