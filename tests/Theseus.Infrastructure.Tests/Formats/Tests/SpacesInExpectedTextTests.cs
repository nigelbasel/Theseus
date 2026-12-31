using Theseus.Infrastructure.Formats.Tests;
using Theseus.Model.Projects;

namespace Theseus.Tests.Formats.Tests;

/// <summary>The spaces in what a test expects are part of it; those its code is laid out with are not.</summary>
[TestFixture]
public class SpacesInExpectedTextTests
{
    private const string CSharp = "tests/Shop.Tests/BasketTests.cs";
    private const string Script = "src/basket.test.ts";

    [TestCase("Assert.That(name, Is.EqualTo(\"  ab \"));", "Assert.That(name, Is.EqualTo(\"ab\"));")]
    [TestCase("Assert.That(name, Is.EqualTo(\"a  b\"));", "Assert.That(name, Is.EqualTo(\"a b\"));")]
    [TestCase("Assert.That(name, Is.EqualTo(\"a, b\"));", "Assert.That(name, Is.EqualTo(\"a,b\"));")]
    [TestCase("Assert.That(name, Is.EqualTo(@\"a \"\" b\"));", "Assert.That(name, Is.EqualTo(@\"a\"\" b\"));")]
    [TestCase("Assert.That(name, Is.EqualTo(' '));", "Assert.That(name, Is.EqualTo('\t'));")]
    public void InCSharp_ExpectedTextWithOtherSpaces_IsListed(string before, string after)
    {
        TestComparison compared = Compare(CSharp, CSharpTest(before), CSharpTest(after));

        Assert.That(compared.Weakenings, Is.Empty);
        Assert.That(compared.ChangedExpectations, Has.Count.EqualTo(1));
    }

    [TestCase("expect(name).toBe(' ab');", "expect(name).toBe('ab');")]
    [TestCase("expect(name).toBe(`a  b`);", "expect(name).toBe(`a b`);")]
    [TestCase("expect(name).toEqual(\"a, b\");", "expect(name).toEqual(\"a,b\");")]
    public void InTypeScript_ExpectedTextWithOtherSpaces_IsListed(string before, string after)
    {
        TestComparison compared = Compare(Script, ScriptTest(before), ScriptTest(after));

        Assert.That(compared.Weakenings, Is.Empty);
        Assert.That(compared.ChangedExpectations, Has.Count.EqualTo(1));
    }

    [Test]
    public void ARowOfDataWithOtherSpaces_IsListed()
    {
        TestComparison compared = Compare(CSharp, CSharpTest("Run(text);", "[TestCase(\" \")]"), CSharpTest("Run(text);", "[TestCase(\"\")]"));

        Assert.That(compared.ChangedExpectations, Has.Count.EqualTo(1));
    }

    [Test]
    public void APartExpectedWithoutItsSpace_WasLoosened()
    {
        Assert.That(Compare(CSharp, CSharpTest("Assert.That(line, Does.Contain(\"Total: \"));"), CSharpTest("Assert.That(line, Does.Contain(\"Total:\"));"))
            .Weakenings.Single().What, Does.StartWith("an assertion was loosened"));
        Assert.That(Compare(Script, ScriptTest("expect(line).toContain('Total: ');"), ScriptTest("expect(line).toContain('Total:');"))
            .Weakenings.Single().What, Does.StartWith("an assertion was loosened"));
    }

    [Test]
    public void AMovedTest_WhoseExpectedTextHasOtherSpaces_IsNotTakenForTheSame()
    {
        string before = CSharpTest("Assert.That(name, Is.EqualTo(\"a  b\"));");
        string moved = before.Replace("BasketTests", "CartTests", StringComparison.Ordinal);

        Assert.That(Compare(CSharp, before, moved).Weakenings, Is.Empty);
        Assert.That(Compare(CSharp, before, moved.Replace("a  b", "a b", StringComparison.Ordinal)).Weakenings, Is.Not.Empty);
    }

    [TestCase("Assert.That(name, Is.EqualTo(\"a, b\"));", "Assert.That(\n            name,\n            Is.EqualTo( \"a, b\" ));")]
    [TestCase("Assert.That(Total(1, 2), Is.EqualTo(3));", "Assert.That(Total(1,2),   Is.EqualTo(3)) ;")]
    [TestCase("Assert.That(text, Is.EqualTo(\"\"\"\n        a\n          b\n        \"\"\"));", "Assert.That(text, Is.EqualTo(\"\"\"\n            a\n              b\n            \"\"\"));")]
    public void InCSharp_AnAssertionLaidOutAnotherWay_IsTheSame(string before, string after)
    {
        TestComparison compared = Compare(CSharp, CSharpTest(before), CSharpTest(after));

        Assert.That(compared.Weakenings, Is.Empty);
        Assert.That(compared.ChangedExpectations, Is.Empty);
    }

    [Test]
    public void InCSharp_ARawStringIndentedOtherwiseWithin_IsListed()
    {
        const string Before = "Assert.That(text, Is.EqualTo(\"\"\"\n        a\n          b\n        \"\"\"));";

        Assert.That(Compare(CSharp, CSharpTest(Before), CSharpTest(Before.Replace("          b", "         b", StringComparison.Ordinal))).ChangedExpectations, Has.Count.EqualTo(1));
    }

    [Test]
    public void InTypeScript_AnAssertionLaidOutAnotherWay_IsTheSame()
    {
        TestComparison compared = Compare(Script, ScriptTest("expect(name).toBe('a, b');"), ScriptTest("expect( name )\n      .toBe( 'a, b' );"));

        Assert.That(compared.Weakenings, Is.Empty);
        Assert.That(compared.ChangedExpectations, Is.Empty);
    }

    private static TestComparison Compare(string path, string before, string after) => new TestChanges([new TestFileChange(path, before, after)], [new CSharpTests(), new ScriptTests()]).Compare();

    private static string CSharpTest(string body, string attribute = "[Test]") =>
        $"public class BasketTests\n{{\n    {attribute}\n    public void Totals(string text)\n    {{\n        {body}\n    }}\n}}\n";

    private static string ScriptTest(string body) => $"describe('basket', () => {{\n  it('adds up', () => {{\n    {body}\n  }});\n}});";
}
