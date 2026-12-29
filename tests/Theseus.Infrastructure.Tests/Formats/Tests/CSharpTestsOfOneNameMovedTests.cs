using Theseus.Infrastructure.Formats.Tests;
using Theseus.Model.Projects;

namespace Theseus.Tests.Formats.Tests;

/// <summary>Tests that share a name are moved one by one.</summary>
[TestFixture]
public class CSharpTestsOfOneNameMovedTests
{
    private const string One = "[Test]\npublic void Totals() { Assert.That(total, Is.EqualTo(5)); }\n";
    private const string Other = "[Test]\npublic void Totals([Values] int n) { Assert.That(n, Is.Positive); }\n";

    [Test]
    public void BothMovedToAnotherFile_IsNoWeakening()
    {
        Assert.That(Moved(One + Other, One + Other, "BasketTests"), Is.Empty);
    }

    [Test]
    public void TheirClassRenamed_IsNoWeakening()
    {
        Assert.That(Moved(One + Other, One + Other, "ShopTests"), Is.Empty);
    }

    [TestCase("BasketTests")]
    [TestCase("ShopTests")]
    public void OneThatAssertsAllTheOtherDoesAndMore_WrittenFirstWhereTheyAreMoved_IsNoWeakening(string into)
    {
        const string more = "[Test]\npublic void Totals(int n) { Assert.That(total, Is.EqualTo(5)); Assert.That(n, Is.Positive); }\n";

        Assert.That(Moved(One + more, more + One, into), Is.Empty);
    }

    [TestCase(One)]
    [TestCase(Other)]
    public void OnlyOneOfThemMoved_WasDeleted(string moved)
    {
        Assert.That(Moved(One + Other, moved, "BasketTests"), Is.EqualTo(new[] { "the test was deleted" }));
    }

    private static IEnumerable<string> Moved(string before, string after, string into) => new TestChanges(
        [
            new TestFileChange("tests/A/BasketTests.cs", $"public class BasketTests\n{{\n{before}}}\n", string.Empty),
            new TestFileChange("tests/B/BasketTests.cs", string.Empty, $"public class {into}\n{{\n{after}}}\n"),
        ],
        [new CSharpTests()]).Compare().Weakenings.Select(weakening => weakening.What);
}
