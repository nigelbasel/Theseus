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

    [Test]
    public void OutOfTheOtherHalfOfAPartialClass_IsNoWeakening() => Assert.That(
        Compare(("partial " + Class("BasketTests", Totals), Class("BasketTests", SetUp(Check) + Totals)), ("partial " + Class("BasketTests", SetUp(Check)), "")), Is.Empty);

    [Test]
    public void OutOfAClassOfTheSameNameThatIsNotItsOtherHalf_IsSaid() => Assert.That(
        Compare((Class("BasketTests", Totals), Class("BasketTests", SetUp(Check) + Totals)), (Class("BasketTests", SetUp(Check) + Pulls), Class("BasketTests", Pulls))),
        Is.EqualTo(new[] { "BasketTests.Totals: the test is now skipped" }));

    [TestCase(true)]
    [TestCase(false)]
    public void OutOfTheBaseOfItsBaseClass_IsNoWeakening(bool isOneFile)
    {
        const string middle = "public class Middle : Fixture { }\n";
        (string, string) test = ("public class BasketTests : Middle\n{\n" + Totals + "}\n", "public class BasketTests : Middle\n{\n" + SetUp(Check) + Totals + "}\n");
        string had = Class("Fixture", SetUp(Check));
        string left = Class("Fixture", "");

        Assert.That(isOneFile ? Compare(test, (had + middle, left + middle)) : Compare(test, (had, left), (middle, middle + "public class More { }\n")), Is.Empty);
    }

    [TestCase("Docker.Ready();", true)]
    [TestCase("", false)]
    public void OutOfAHelpersHelper_IsNoWeakeningOnlyWhereTheOneLeadsToTheOther(string call, bool isLedTo) => Assert.That(
        Compare((Class("BasketTests", Method("Totals", "Shop.Open(); " + Asserts)), Class("BasketTests", Method("Totals", Check + Asserts))),
            (Class("Shop", $"public static void Open() {{ {call} }}\n"), ""), (Helper, "")),
        isLedTo ? Is.Empty : Is.EqualTo(new[] { "BasketTests.Totals: the test is now skipped" }));

    [Test]
    public void OutOfAnAttribute_IsNoWeakeningOnlyForATestItWasOn()
    {
        string attribute = $"public class NeedsDockerAttribute : Attribute\n{{\npublic void BeforeTest(ITest test) {{ {Check} }}\n}}\n";

        Assert.That(Compare((Class("BasketTests", "[NeedsDocker]\n" + Totals + Pulls), Class("BasketTests", SetUp(Check) + Totals + Pulls)), (attribute, "")),
            Is.EqualTo(new[] { "BasketTests.Pulls: the test is now skipped" }));
    }

    [TestCase("public class Fixture { }\n", "public class BasketTests : Fixture\n{\n")]
    [TestCase("public partial class BasketTests { }\n", "public partial class BasketTests\n{\n")]
    public void OutOfAnAttributeOnItsBaseClassOrItsOtherHalf_IsNoWeakening(string marked, string opening)
    {
        string attribute = $"public class NeedsDockerAttribute : Attribute\n{{\npublic void BeforeTest(ITest test) {{ {Check} }}\n}}\n";

        Assert.That(Compare((opening + Totals + "}\n", opening + SetUp(Check) + Totals + "}\n"), ("[NeedsDocker]\n" + marked, marked), (attribute, "")), Is.Empty);
    }

    [TestCase("Shop", true)]
    [TestCase("Shop.Baskets", true)]
    [TestCase("Shop.Prices", false)]
    public void OutOfTheSetUpOfANamespace_IsNoWeakeningOnlyForATestInIt(string of, bool isInIt)
    {
        const string space = "namespace Shop.Baskets;\n";
        string fixture = $"namespace {of};\n[SetUpFixture]\n" + Class("Everything", $"[OneTimeSetUp]\npublic void Start() {{ {Check} }}\n");

        Assert.That(Compare((space + Class("BasketTests", Totals), space + Class("BasketTests", SetUp(Check) + Totals)), (fixture, "")),
            isInIt ? Is.Empty : Is.EqualTo(new[] { "BasketTests.Totals: the test is now skipped" }));
    }

    private static string Method(string name, string body) => $"[Test]\npublic void {name}() {{ {body} }}\n";

    private static string SetUp(string body) => $"[SetUp]\npublic void SetUp() {{ {body} }}\n";

    private static string Class(string name, string members) => $"public class {name}\n{{\n{members}}}\n";

    private static IEnumerable<string> Compare(params (string Before, string After)[] files) =>
        new TestChanges([.. files.Select((file, at) => new TestFileChange($"tests/File{at}Tests.cs", file.Before, file.After))], [new CSharpTests()]).Compare()
            .Weakenings.Select(weakening => $"{weakening.Test}: {weakening.What}");
}
