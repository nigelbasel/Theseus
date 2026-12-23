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

    private static TestComparison Compare(string before, string after) =>
        new TestChanges([new TestFileChange("tests/BasketTests.cs", before, after)], [new CSharpTests()]).Compare();
}
