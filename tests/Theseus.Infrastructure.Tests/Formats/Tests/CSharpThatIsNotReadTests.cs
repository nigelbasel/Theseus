using Theseus.Infrastructure.Formats.Tests;
using Theseus.Model.Projects;

namespace Theseus.Tests.Formats.Tests;

/// <summary>C# that was not read is said not to have been compared, never passed over.</summary>
[TestFixture]
public class CSharpThatIsNotReadTests
{
    private const string Source = "public class BasketTests\n{\n    [Test]\n    public void Totals()\n    {\n        Assert.That(total, Is.EqualTo(5));\n    }\n}\n";

    [Test]
    public void AFileThatDoesNotParse_IsSaid_WithTheLine()
    {
        TestComparison compared = Compare(Source, Source.Replace("Is.EqualTo(5));", "Is.EqualTo(5);", StringComparison.Ordinal));

        Assert.That(compared.Weakenings, Is.Empty);
        Assert.That(compared.NotCompared.Single(), Does.StartWith("tests/BasketTests.cs: Theseus could not read it (line 6: "));
    }

    [Test]
    public void ATestPutBehindACondition_WasDeleted_AndTheConditionIsSaid()
    {
        TestComparison compared = Compare(Source, Source.Replace("    [Test]", "#if NEVER\n    [Test]", StringComparison.Ordinal).Replace("    }\n}", "    }\n#endif\n}", StringComparison.Ordinal));

        Assert.That(compared.Weakenings.Single().What, Is.EqualTo("the test was deleted"));
        Assert.That(compared.NotCompared.Single(), Does.Contain("#if"));
    }

    [TestCase("src/Shop/Basket.cs")]
    [TestCase("src/Shop/BasketSpecs.cs")]
    [TestCase("src/Shop/BasketShould.cs")]
    public void AFileThatDoesNotParse_IsSaid_WhateverItsPath(string path)
    {
        TestComparison compared = Compare(Source, Source.Replace("Is.EqualTo(5));", "Is.EqualTo(5);", StringComparison.Ordinal), path);

        Assert.That(compared.NotCompared.Single(), Does.StartWith($"{path}: Theseus could not read it (line 6: "));
    }

    [Test]
    public void AFileWithNoTestsThatDoesNotParse_IsPassedOver()
    {
        const string code = "public class Basket\n{\n    public int Total() => 5;\n}\n";

        Assert.That(Compare(code, code.Replace("=> 5;", "=> 5", StringComparison.Ordinal), "src/Shop/Basket.cs").NotCompared, Is.Empty);
    }

    [TestCase("", "#if !DEBUG")]
    [TestCase("#if !NET8_0", "#if !NEVER")]
    [TestCase("#if !A\n#if !B", "#if !A\n#if !C")]
    [TestCase("#if NET8_0", "#if NEVER")]
    [TestCase("#if A\n#elif NET8_0", "#if A\n#elif NEVER")]
    public void AChangedConditionRoundATest_IsSaid(string before, string after)
    {
        Assert.That(Compare(Under(before, "    [Test]", "    }\n"), Under(after, "    [Test]", "    }\n")).NotCompared.Single(), Does.Contain("#if"));
    }

    [TestCase("#if NET8_0\nX\n#if NEVER\nY\n#endif\n#endif", "#if NET8_0\n#if NEVER\nX\n#endif\nY\n#endif")]
    [TestCase("#if NET8_0\nX\n#elif NEVER\n#endif", "#if NET8_0\n#elif NEVER\nX\n#endif")]
    [TestCase("#if !A\nX\n#if !B\nY\n#endif\n#endif", "#if !A\n#if !B\nX\n#endif\nY\n#endif")]
    [TestCase("#if !A\nX\n#endif\n#if !B\n#endif", "#if !A\n#endif\n#if !B\nX\n#endif")]
    public void ATestMovedUnderAConditionAlreadyThere_IsSaid(string before, string after)
    {
        Assert.That(Compare(With(before), With(after)).NotCompared.Single(), Does.Contain("#if"));
    }

    [Test]
    public void ARowMovedUnderAConditionAlreadyThere_IsSaid()
    {
        const string before = "[TestCase(1)]\n[TestCase(2)]\n#if !CI\n[TestCase(3)]\n#endif\npublic void Totals(int n)\n{\nAssert.That(n, Is.Positive);\n}";
        const string after = "[TestCase(1)]\n#if !CI\n[TestCase(2)]\n[TestCase(3)]\n#endif\npublic void Totals(int n)\n{\nAssert.That(n, Is.Positive);\n}";

        Assert.That(Compare(With(before), With(after)).NotCompared.Single(), Does.Contain("#if"));
    }

    [TestCase("[Test]\n#if !CI\n[Ignore(\"desk\")]\n[Category(\"slow\")]\n#endif", "[Test]\n[Ignore(\"desk\")]\n#if !CI\n[Category(\"slow\")]\n#endif")]
    [TestCase("[Category(\"a\")]\n[Test]\n#if !CI\n[Category(\"slow\")]\n#endif", "[Category(\"a\")]\n#if !CI\n[Test]\n[Category(\"slow\")]\n#endif")]
    [TestCase("[TestCaseSource(\"A\")]\n[TestCaseSource(\"B\")]\n#if !CI\n[Category(\"slow\")]\n#endif", "[TestCaseSource(\"A\")]\n#if !CI\n[TestCaseSource(\"B\")]\n[Category(\"slow\")]\n#endif")]
    public void AnAttributeMovedAcrossAConditionAlreadyThere_IsSaid(string before, string after)
    {
        const string method = "\npublic void Totals()\n{\nAssert.That(total, Is.EqualTo(5));\n}";

        Assert.That(Compare(With(before + method), With(after + method)).NotCompared.Single(), Does.Contain("#if"));
    }

    [Test]
    public void AnAttributeOfTheClassMovedAcrossAConditionAlreadyThere_IsSaid()
    {
        const string before = "#if !CI\n[Ignore(\"desk\")]\n[Category(\"slow\")]\n#endif\n";
        const string after = "[Ignore(\"desk\")]\n#if !CI\n[Category(\"slow\")]\n#endif\n";

        Assert.That(Compare(before + Source, after + Source).NotCompared.Single(), Does.Contain("#if"));
    }

    [Test]
    public void AConditionPutRoundAnAssertion_IsSaid()
    {
        Assert.That(Compare(Source, Under("#if !DEBUG", "        Assert", "5));\n")).NotCompared.Single(), Does.Contain("#if"));
    }

    [Test]
    public void ATestMovedToTheOtherBranch_IsSaid()
    {
        string before = Under("#if !DEBUG", "    [Test]", "    }\n");

        Assert.That(Compare(before, before.Replace("#if !DEBUG", "#if DEBUG\n#else", StringComparison.Ordinal).Replace("#else", "#elif !X", StringComparison.Ordinal)).NotCompared.Single(),
            Does.Contain("#if"));
    }

    [Test]
    public void AConditionThatStays_OrIsRoundNoTest_IsNotSaid()
    {
        string conditional = Under("#if !DEBUG", "    [Test]", "    }\n");

        Assert.That(Compare(conditional, conditional.Replace("total,", "sum,", StringComparison.Ordinal)).NotCompared, Is.Empty);
        Assert.That(Compare("public class Basket { }", "#if DEBUG\npublic class Basket { }\n#endif", "src/Shop/Basket.cs").NotCompared, Is.Empty);
    }

    private static string With(string body) => $"public class BasketTests\n{{\n{body}\n}}\n"
        .Replace("\nX\n", "\n[Test]\npublic void Totals()\n{\nAssert.That(total, Is.EqualTo(5));\n}\n", StringComparison.Ordinal)
        .Replace("\nY\n", "\n[Test]\npublic void Empties()\n{\nAssert.That(count, Is.Zero);\n}\n", StringComparison.Ordinal);

    private static string Under(string condition, string from, string to)
    {
        string end = string.Concat(Enumerable.Repeat("#endif\n", condition.Split("#if").Length - 1));

        return condition.Length == 0 ? Source : Source.Replace(from, $"{condition}\n{from}", StringComparison.Ordinal).Replace(to, $"{to}{end}", StringComparison.Ordinal);
    }

    private static TestComparison Compare(string before, string after, string path = "tests/BasketTests.cs") =>
        new TestChanges([new TestFileChange(path, before, after)], [new CSharpTests()]).Compare();
}
