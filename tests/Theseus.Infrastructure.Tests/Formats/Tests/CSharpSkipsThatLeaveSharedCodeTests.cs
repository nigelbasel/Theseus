using Theseus.Infrastructure.Formats.Tests;
using Theseus.Model.Projects;

namespace Theseus.Tests.Formats.Tests;

/// <summary>A check that leaves shared code is excused only for a test that had it, in its own file or from a helper in another.</summary>
[TestFixture]
public class CSharpSkipsThatLeaveSharedCodeTests
{
    private const string Check = "if (!docker) { Assert.Ignore(\"no\"); }";
    private const string Asserts = "Assert.That(total, Is.EqualTo(5));";
    private static readonly string Pulls = Method("Pulls", Asserts);
    private static readonly string Totals = Method("Totals", Asserts);
    private static readonly string Helper = Class("Docker", $"public static void Ready() {{ {Check} }}\n");

    [Test]
    public void PutInTheSetUpOfAnotherFilesClass_IsSaidOfItsTest() => Assert.That(
        Compare((Class("ShopTests", SetUp(Check) + Pulls), Class("ShopTests", SetUp("") + Pulls)), (Class("BasketTests", SetUp("") + Totals), Class("BasketTests", SetUp(Check) + Totals))),
        Is.EqualTo(new[] { "BasketTests.Totals: the test is now skipped" }));

    [Test]
    public void PutInATestOfAnotherFile_IsSaidOfIt() => Assert.That(
        Compare((Class("ShopTests", SetUp(Check) + Pulls), Class("ShopTests", Pulls)), (Class("BasketTests", Totals), Class("BasketTests", Method("Totals", Check + Asserts)))),
        Is.EqualTo(new[] { "BasketTests.Totals: the test is now skipped" }));

    [Test]
    public void PutInATestOfAnotherClassInTheFile_IsSaidOfIt() => Assert.That(
        Compare((Class("ShopTests", SetUp(Check) + Pulls) + Class("BasketTests", Totals), Class("ShopTests", Pulls) + Class("BasketTests", Method("Totals", Check + Asserts)))),
        Is.EqualTo(new[] { "BasketTests.Totals: the test is now skipped" }));

    [Test]
    public void OutOfAHelperOfAnotherFile_IntoATestThatNeverCalledIt_IsSaidOfIt() => Assert.That(
        Compare((Helper, ""), (Class("BasketTests", Totals), Class("BasketTests", Method("Totals", Check + Asserts)))),
        Is.EqualTo(new[] { "BasketTests.Totals: the test is now skipped" }));

    [Test]
    public void OutOfTheSetUpIntoTheTest_WithANewCheckBesideIt_IsSaid() => Assert.That(
        Compare((Class("BasketTests", SetUp(Check) + Totals), Class("BasketTests", Method("Totals", $"{Check} if (slow) {{ Assert.Ignore(\"slow\"); }} {Asserts}")))),
        Is.EqualTo(new[] { "BasketTests.Totals: the test is now skipped" }));

    [TestCase("Docker.Ready();", "")]
    [TestCase("", "Docker.Ready();")]
    public void OutOfAHelperOfAnotherFile_IntoTheTestThatCalledIt_IsNoWeakening(string inTest, string inSetUp) => Assert.That(
        Compare((Helper, ""), (Class("BasketTests", SetUp(inSetUp) + Method("Totals", inTest + Asserts)), Class("BasketTests", Method("Totals", Check + Asserts)))), Is.Empty);

    [Test]
    public void OutOfAHelperOfAnotherFile_IntoTheTestThatCalledIt_WithANewCheckBesideIt_IsSaid() => Assert.That(
        Compare((Helper, ""), (Class("BasketTests", Method("Totals", "Docker.Ready(); " + Asserts)), Class("BasketTests", Method("Totals", $"{Check} if (slow) {{ Assert.Ignore(\"slow\"); }} {Asserts}")))),
        Is.EqualTo(new[] { "BasketTests.Totals: the test is now skipped" }));

    [Test]
    public void OutOfTheSetUpOfABaseClassInAnotherFile_IntoTheClassBuiltOnIt_IsNoWeakening()
    {
        string before = "public class BasketTests : Fixture\n{\n" + Totals + "}\n";

        Assert.That(Compare((Class("Fixture", SetUp(Check)), Class("Fixture", "")), (before, Class("BasketTests", SetUp(Check) + Totals))), Is.Empty);
    }

    private static string Method(string name, string body) => $"[Test]\npublic void {name}() {{ {body} }}\n";

    private static string SetUp(string body) => $"[SetUp]\npublic void SetUp() {{ {body} }}\n";

    private static string Class(string name, string members) => $"public class {name}\n{{\n{members}}}\n";

    private static IEnumerable<string> Compare(params (string Before, string After)[] files) =>
        new TestChanges([.. files.Select((file, at) => new TestFileChange($"tests/File{at}Tests.cs", file.Before, file.After))], [new CSharpTests()]).Compare()
            .Weakenings.Select(weakening => $"{weakening.Test}: {weakening.What}");
}
