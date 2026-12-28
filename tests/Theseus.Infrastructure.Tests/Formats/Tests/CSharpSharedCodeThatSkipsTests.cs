using Theseus.Infrastructure.Formats.Tests;
using Theseus.Model.Projects;

namespace Theseus.Tests.Formats.Tests;

/// <summary>Code that tests share can skip them all.</summary>
[TestFixture]
public class CSharpSharedCodeThatSkipsTests
{
    private const string Test = "[Test]\npublic void Totals() { Ready(); Assert.That(total, Is.EqualTo(5)); }\n";
    private const string SetUp = "[SetUp]\npublic void SetUp() { }\n";
    private const string Skips = "[SetUp]\npublic void SetUp() { Assert.Ignore(\"slow\"); }\n";

    [TestCase(SetUp, Skips)]
    [TestCase("", "[OneTimeSetUp]\npublic void Once() { Assert.Ignore(\"slow\"); }\n")]
    [TestCase("private void Ready() { }\n", "private void Ready() { Assert.Inconclusive(\"slow\"); }\n")]
    [TestCase("private void Ready() { }\n", "private void Ready() { throw new IgnoreException(\"slow\"); }\n")]
    [TestCase("private void Ready() { }\n", "private void Ready() { Assume.That(folder, Is.Not.Null); }\n")]
    [TestCase("private void Ready() { }\n", "private void Ready() { Assert.SkipUnless(isReady, \"slow\"); }\n")]
    [TestCase(Skips, Skips + "private void Ready() { Assert.Ignore(\"slow\"); }\n")]
    public void ASkipPutInIt_IsSaid(string before, string after)
    {
        Assert.That(Compare(("tests/A.cs", Class(before + Test), Class(after + Test))), Is.EqualTo(new[] { "it may now skip tests that ran" }));
    }

    [Test]
    public void ASkipPutInAFileOfHelpers_IsSaid()
    {
        const string helper = "public static class DockerTests\n{\npublic static void Ready() { Assert.That(docker, Is.Not.Null); }\n}\n";
        string skips = helper.Replace("Assert.That(", "Assert.Ignore(\"slow\"); Assert.That(", StringComparison.Ordinal);

        Assert.That(Compare(("tests/DockerTests.cs", helper, skips)), Is.EqualTo(new[] { "it may now skip tests that ran" }));
    }

    [Test]
    public void ASkipPutInAClassAsItIsMoved_IsSaid()
    {
        Assert.That(Compare(("tests/A.cs", Class(SetUp + Test), ""), ("tests/B.cs", "", Class(Skips + Test))), Is.EqualTo(new[] { "it may now skip tests that ran" }));
    }

    [Test]
    public void AClassMovedWithTheSkipItHad_IsNoWeakening()
    {
        Assert.That(Compare(("tests/A.cs", Class(Skips + Test), ""), ("tests/B.cs", "", Class(Skips + Test))), Is.Empty);
    }

    [Test]
    public void ANewClassThatSkips_IsNoWeakening()
    {
        string added = Class(Skips + Test).Replace("BasketTests", "ShopTests", StringComparison.Ordinal);

        Assert.That(Compare(("tests/A.cs", Class(Test), Class(Test) + added)), Is.Empty);
        Assert.That(Compare(("tests/A.cs", Class(Test), Class(Test)), ("tests/B.cs", "", added)), Is.Empty);
    }

    [Test]
    public void ASkipTakenOut_IsNoWeakening()
    {
        Assert.That(Compare(("tests/A.cs", Class(Skips + Test), Class(SetUp + Test))), Is.Empty);
    }

    private static string Class(string members) => $"public class BasketTests\n{{\n{members}}}\n";

    private static IEnumerable<string> Compare(params (string Path, string Before, string After)[] files) =>
        new TestChanges([.. files.Select(file => new TestFileChange(file.Path, file.Before, file.After))], [new CSharpTests()]).Compare().Weakenings.Select(weakening => weakening.What);
}
