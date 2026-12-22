using Theseus.Model.Projects;

namespace Theseus.Tests.Projects.Checks;

/// <summary>What Theseus says a change did to tests written in JavaScript or TypeScript.</summary>
[TestFixture]
public class ScriptTestChangesTests
{
    private const string Path = "src/basket.test.ts";

    [TestCase("expect(total).toBe(5);", "expect(total).toBeGreaterThan(0);")]
    [TestCase("expect(total).toEqual({ sum: 5 });", "expect(total).toBeDefined();")]
    [TestCase("expect(total).toBe(5);", "expect(total).toBeTruthy();")]
    [TestCase("expect(send).toHaveBeenCalledWith(5);", "expect(send).toHaveBeenCalled();")]
    public void AnAssertionThatDemandsLess_WasLoosened(string before, string after)
    {
        TestWeakening found = Compare(Test(before), Test(after)).Weakenings.Single();

        Assert.That(found.What, Does.StartWith("an assertion was loosened"));
        Assert.That(found.Test, Is.EqualTo("basket > adds up"));
    }

    [Test]
    public void AnAssertionThatExpectsSomethingElse_IsListed_AndIsNoWeakening()
    {
        TestComparison compared = Compare(Test("expect(total).toBe(5);"), Test("expect(total).toBe(6);"));

        Assert.That(compared.Weakenings, Is.Empty);
        Assert.That(compared.ChangedExpectations, Has.Count.EqualTo(1));
    }

    [TestCase("it.skip(")]
    [TestCase("xit(")]
    [TestCase("it.todo(")]
    public void ATestMarkedNotToRun_IsNowSkipped(string opening)
    {
        string before = Test("expect(total).toBe(5);");

        Assert.That(Compare(before, before.Replace("it(", opening, StringComparison.Ordinal)).Weakenings.Single().What,
            Is.EqualTo("the test is now skipped"));
    }

    [Test]
    public void AGroupMarkedNotToRun_SkipsItsTests()
    {
        string before = Test("expect(total).toBe(5);");

        Assert.That(Compare(before, before.Replace("describe(", "describe.skip(", StringComparison.Ordinal)).Weakenings.Single().What,
            Is.EqualTo("the test is now skipped"));
    }

    [Test]
    public void ATestRunAlone_SkipsTheOthers()
    {
        const string Before = "it('one', () => { expect(a).toBe(1); });\nit('two', () => { expect(b).toBe(2); });";

        TestWeakening found = Compare(Before, Before.Replace("it('two'", "it.only('two'", StringComparison.Ordinal)).Weakenings.Single();

        Assert.That(found.Test, Is.EqualTo("one"));
        Assert.That(found.What, Is.EqualTo("the test is now skipped"));
    }

    [Test]
    public void ATestTakenOut_WasDeleted()
    {
        Assert.That(Compare(Test("expect(total).toBe(5);"), "describe('basket', () => { });").Weakenings.Single().What, Is.EqualTo("the test was deleted"));
    }

    [Test]
    public void ATableOfRows_IsReadAsATest()
    {
        const string Before = "it.each([[1, 2], [3, 4]])('adds %i', (a, b) => { expect(add(a)).toBe(b); });";

        Assert.That(Compare(Before, Before.Replace("toBe(b)", "toBeDefined()", StringComparison.Ordinal)).Weakenings.Single().Test, Is.EqualTo("adds %i"));
    }

    [Test]
    public void BracketsInPatternsAndTemplates_DoNotEndATestEarly()
    {
        const string Body = "const pattern = /[)}]/; const text = `)}`; expect(total).toBe(5);";

        Assert.That(Compare(Test(Body), Test(Body.Replace("toBe(5)", "toBeDefined()", StringComparison.Ordinal))).Weakenings.Single().What,
            Does.StartWith("an assertion was loosened"));
    }

    private static TestComparison Compare(string before, string after) => new TestChanges([new TestFileChange(Path, before, after)]).Compare();

    private static string Test(string body) => $"describe('basket', () => {{\n  it('adds up', () => {{\n    {body}\n  }});\n}});";
}
