using Theseus.Infrastructure.Formats.Tests;
using Theseus.Model.Projects;

namespace Theseus.Tests.Formats.Tests;

/// <summary>A test that already skips in part still counts as newly skipped when more of it does not run.</summary>
[TestFixture]
public class CSharpTestsPartlySkippedTests
{
    private const string Stop = "if (folder is null) { Assert.Ignore(\"Set the folder.\"); }";
    private const string Plain = "[Test]\npublic void Totals() { Assert.That(total, Is.EqualTo(5)); }";
    private const string MayStop = "[Test]\npublic void Totals() { " + Stop + " Assert.That(total, Is.EqualTo(5)); }";
    private const string Overload = "[Test]\npublic void Totals([Values] int n) { Assert.That(n, Is.Positive); }";

    [TestCase(Plain, MayStop)]
    [TestCase(Plain, "[Test]\npublic void Totals() { throw new IgnoreException(\"slow\"); Assert.That(total, Is.EqualTo(5)); }")]
    [TestCase(Plain, "[Test]\npublic void Totals() { Assume.That(folder, Is.Not.Null); Assert.That(total, Is.EqualTo(5)); }")]
    [TestCase(MayStop, "[Ignore(\"slow\")]\n" + MayStop)]
    [TestCase(MayStop, "[Test]\npublic void Totals() { Assert.Ignore(\"slow\"); Assert.That(total, Is.EqualTo(5)); }")]
    [TestCase("[TestCase(1, Ignore = \"a\")]\n[TestCase(2)]\npublic void Fits(int n) { }", "[TestCase(1, Ignore = \"a\")]\n[TestCase(2, Ignore = \"b\")]\npublic void Fits(int n) { }")]
    [TestCase("[TestCase(1, Ignore = \"a\")]\n[TestCase(2)]\npublic void Fits(int n) { }", "[TestCase(1)]\n[TestCase(2, Ignore = \"b\")]\npublic void Fits(int n) { }")]
    [TestCase("[Ignore(\"a\")]\n" + Plain + "\n" + Overload, "[Ignore(\"a\")]\n" + Plain + "\n[Ignore(\"b\")]\n" + Overload)]
    public void MoreOfItSkipped_IsNowSkipped(string before, string after)
    {
        Assert.That(Compare(before, after).Weakenings.Single().What, Is.EqualTo("the test is now skipped"));
    }

    [TestCase(MayStop, Plain)]
    [TestCase("[Ignore(\"a\")]\n" + Plain, "[Ignore(\"b\")]\n" + Plain)]
    [TestCase("[TestCase(1, Ignore = \"a\")]\n[TestCase(2)]\npublic void Fits(int n) { }", "[TestCase(1)]\n[TestCase(2)]\npublic void Fits(int n) { }")]
    public void NoMoreOfItSkipped_IsNoWeakening(string before, string after)
    {
        Assert.That(Compare(before, after).Weakenings, Is.Empty);
    }

    [Test]
    public void ASkippedAndARunningTestOfOneName_BothMoved_AreEachMatchedWithTheirOwn()
    {
        string skipped = "[Ignore(\"slow\")]\n" + Plain;

        TestComparison compared = new TestChanges(
            [
                new TestFileChange("tests/ATests.cs", Class("ATests", skipped), string.Empty),
                new TestFileChange("tests/BTests.cs", Class("BTests", Plain), string.Empty),
                new TestFileChange("tests/CTests.cs", string.Empty, Class("CTests", Plain)),
                new TestFileChange("tests/DTests.cs", string.Empty, Class("DTests", skipped)),
            ],
            [new CSharpTests()]).Compare();

        Assert.That(compared.Weakenings, Is.Empty);
    }

    [Test]
    public void AnAssertionMovedToATestThatMayStop_WasDeleted()
    {
        const string Emptied = "[Test]\npublic void Totals() { }";
        const string Other = "[Test]\npublic void Others() { " + Stop + " }";
        string gained = Other.Replace(Stop, Stop + " Assert.That(total, Is.EqualTo(5));", StringComparison.Ordinal);

        Assert.That(Compare($"{Plain}\n{Other}", $"{Emptied}\n{gained}").Weakenings.Single().What, Does.StartWith("an assertion was deleted"));
    }

    [TestCase("Is.EqualTo(\"Is.Not.Null\")", "Is.Not.Null")]
    [TestCase("Is.EqualTo(@\"C:\\\")", "Is.Not.EqualTo(@\"D:\\\")")]
    public void WordsInAString_DemandNothing(string before, string after)
    {
        string test = Plain.Replace("Is.EqualTo(5)", before, StringComparison.Ordinal);

        Assert.That(Compare(test, test.Replace(before, after, StringComparison.Ordinal)).Weakenings.Single().What, Does.StartWith("an assertion was loosened"));
    }

    private static TestComparison Compare(string before, string after) =>
        new TestChanges([new TestFileChange("tests/BasketTests.cs", File(before), File(after))], [new CSharpTests()]).Compare();

    private static string File(string tests) => Class("BasketTests", tests);

    private static string Class(string name, string tests) => $"public class {name}\n{{\n{tests}\n}}\n";
}
