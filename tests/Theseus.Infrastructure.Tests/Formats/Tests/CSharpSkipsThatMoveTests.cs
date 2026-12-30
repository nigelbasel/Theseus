using Theseus.Infrastructure.Formats.Tests;
using Theseus.Model.Projects;

namespace Theseus.Tests.Formats.Tests;

/// <summary>A check that skips a test is no weakening where it is only moved or renamed, and is one for a test that did not have it.</summary>
[TestFixture]
public class CSharpSkipsThatMoveTests
{
    private const string Check = "if (!docker) { Assert.Ignore(\"no\"); }";
    private const string Asserts = "Assert.That(total, Is.EqualTo(5));";

    [Test]
    public void AClassOfHelpersRenamed_IsNoWeakening()
    {
        string before = Class("BasketTests", Method("Totals", $"Docker.Ready(); {Asserts}")) + Class("Docker", $"public static void Ready() {{ {Check} }}\n");

        Assert.That(Compare(before, before.Replace("Docker", "DockerNeeded", StringComparison.Ordinal)), Is.Empty);
    }

    [Test]
    public void AClassOfHelpersRenamedInAFileOfItsOwn_IsNoWeakening()
    {
        string before = Class("DockerTests", $"public static void Ready() {{ {Check} }}\n");

        Assert.That(Compare(before, before.Replace("DockerTests", "DockerNeededTests", StringComparison.Ordinal)), Is.Empty);
    }

    [Test]
    public void MovedFromTheSetUpToAClassItCalls_IsNoWeakening()
    {
        string test = Method("Totals", Asserts);

        Assert.That(Compare(Class("BasketTests", SetUp(Check) + test),
            Class("BasketTests", SetUp("Docker.Ready();") + test) + Class("Docker", $"public static void Ready() {{ {Check} }}\n")), Is.Empty);
    }

    [TestCase("private void Ready() { " + Check + " }\n", "Ready(); ")]
    [TestCase("[SetUp]\npublic void SetUp() { " + Check + " }\n", "")]
    public void PulledOutOfEveryTestThatHadIt_IsNoWeakening(string shared, string call)
    {
        string before = Class("BasketTests", Method("Totals", $"{Check} {Asserts}") + Method("Empties", $"{Check} {Asserts}"));
        string after = Class("BasketTests", shared + Method("Totals", $"{call}{Asserts}") + Method("Empties", $"{call}{Asserts}"));

        Assert.That(Compare(before, after), Is.Empty);
        Assert.That(Compare(after, before), Is.Empty);
    }

    [Test]
    public void PulledOutOfOneTestIntoAMethodOnlyItCalls_IsNoWeakening()
    {
        string other = Method("Empties", Asserts);

        Assert.That(Compare(Class("BasketTests", Method("Totals", $"{Check} {Asserts}") + other),
            Class("BasketTests", $"private void Ready() {{ {Check} }}\n" + Method("Totals", $"Ready(); {Asserts}") + other)), Is.Empty);
    }

    [Test]
    public void OneTestsCheckOfTwo_PutInTheSetUp_IsSaidOfTheOther()
    {
        string other = Method("Empties", Asserts);

        Assert.That(Compare(Class("BasketTests", Method("Totals", $"{Check} {Asserts}") + other), Class("BasketTests", SetUp(Check) + Method("Totals", Asserts) + other)),
            Is.EqualTo(new[] { "BasketTests.Empties: the test is now skipped" }));
    }

    [Test]
    public void ATestThatNowCallsACheckAlreadyThere_IsSaid()
    {
        string helper = $"private void Ready() {{ {Check} }}\n";

        Assert.That(Compare(Class("BasketTests", helper + Method("Totals", Asserts)), Class("BasketTests", helper + Method("Totals", $"Ready(); {Asserts}"))),
            Is.EqualTo(new[] { "BasketTests.Totals: the test is now skipped" }));
    }

    [Test]
    public void ACheckAddedForANewTestOnly_IsNoWeakening()
    {
        string old = Method("Totals", Asserts);

        Assert.That(Compare(Class("BasketTests", old), Class("BasketTests", old + $"private void Ready() {{ {Check} }}\n" + Method("Pulls", $"Ready(); {Asserts}"))), Is.Empty);
    }

    [TestCase("page.Ready();")]
    [TestCase("page?.Ready();")]
    [TestCase("int Ready = 1;")]
    public void ACheckAddedForANewTest_NamedAsSomethingElseAnOldTestUses_IsNoWeakening(string use)
    {
        string old = Method("Totals", $"{use} {Asserts}");

        Assert.That(Compare(Class("BasketTests", old), Class("BasketTests", old + $"private void Ready() {{ {Check} }}\n" + Method("Pulls", $"Ready(); {Asserts}"))), Is.Empty);
    }

    [TestCase("Ready();")]
    [TestCase("this.Ready();")]
    [TestCase("BasketTests.Ready();")]
    [TestCase("Run(Ready);")]
    public void ACheckPutInAMethodATestCalls_IsSaidHoweverItIsCalled(string call)
    {
        string before = Class("BasketTests", "private void Ready() { }\n" + Method("Totals", $"{call} {Asserts}"));

        Assert.That(Compare(before, before.Replace("Ready() { }", $"Ready() {{ {Check} }}", StringComparison.Ordinal)), Is.EqualTo(new[] { "BasketTests.Totals: the test is now skipped" }));
    }

    [Test]
    public void ACheckInTheSetUpOfABaseClass_IsSaidOfItsTests()
    {
        string tests = "public class BasketTests : Fixture\n{\n" + Method("Totals", Asserts) + "}\n";

        Assert.That(Compare(Class("Fixture", SetUp("")) + tests, Class("Fixture", SetUp(Check)) + tests), Is.EqualTo(new[] { "BasketTests.Totals: the test is now skipped" }));
    }

    [Test]
    public void ANewOverloadInAClassWhoseSetUpSkips_IsNoWeakening()
    {
        string old = SetUp(Check) + Method("Totals", Asserts);

        Assert.That(Compare(Class("BasketTests", old), Class("BasketTests", old + "[Test]\npublic void Totals([Values] int n) { Assert.That(n, Is.Positive); }\n")), Is.Empty);
    }

    [Test]
    public void AnAssertionMovedBetweenTestsWithTheSameCheck_IsNoWeakening()
    {
        const string more = "Assert.That(count, Is.Zero);";
        string before = Class("BasketTests", Method("Totals", $"{Check} {Asserts} {more}") + Method("Empties", $"{Check} {Asserts}"));
        string after = Class("BasketTests", Method("Totals", $"{Check} {Asserts}") + Method("Empties", $"{Check} {Asserts} {more}"));

        Assert.That(Compare(before, after), Is.Empty);
    }

    private static string Method(string name, string body) => $"[Test]\npublic void {name}() {{ {body} }}\n";

    private static string SetUp(string body) => $"[SetUp]\npublic void SetUp() {{ {body} }}\n";

    private static string Class(string name, string members) => $"public class {name}\n{{\n{members}}}\n";

    private static IEnumerable<string> Compare(string before, string after) => new TestChanges([new TestFileChange("tests/BasketTests.cs", before, after)], [new CSharpTests()])
        .Compare().Weakenings.Select(weakening => $"{weakening.Test}: {weakening.What}");
}
