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
    [TestCase("assert.equal(total, 5);", "assert.isAbove(total, 0);")]
    [TestCase("assert.equal(total, 5);", "assert.isOk(total);")]
    [TestCase("assert.equal(total, 5);", "assert(total);")]
    [TestCase("assert.strictEqual(total, 5);", "assert.isTrue(total > 0);")]
    [TestCase("assert.equal(text, 'a, (b');", "assert.include(text, 'a');")]
    [TestCase("assert.isAbove(total, 4);", "assert.isAbove(total, 0);")]
    [TestCase("assert.equal(total, 5);", "assert(true);")]
    [TestCase("assert.equal(total, 5);", "assert.isNumber(total);")]
    [TestCase("assert.throws(() => run(1), 'full');", "assert.throws(() => run(1));")]
    public void AnAssertionThatDemandsLess_WasLoosened(string before, string after)
    {
        TestWeakening found = Compare(Test(before), Test(after)).Weakenings.Single();

        Assert.That(found.What, Does.StartWith("an assertion was loosened"));
        Assert.That(found.Test, Is.EqualTo("basket > adds up"));
    }

    [TestCase("expect(total).toBe(5);", "expect(name).toBe('x');")]
    [TestCase("assert.equal(total, 5);", "assert.equal(name, 'x');")]
    public void AnAssertionReplacedByOneAboutSomethingElse_WasDeleted(string before, string after)
    {
        Assert.That(Compare(Test(before), Test(after)).Weakenings.Single().What, Does.StartWith("an assertion was deleted"));
    }

    [TestCase("expect(total).toBe(5);", "expect(total).toBe(6);")]
    [TestCase("assert.equal(total, 5);", "assert.equal(total, 6);")]
    public void AnAssertionThatExpectsSomethingElse_IsListed_AndIsNoWeakening(string before, string after)
    {
        TestComparison compared = Compare(Test(before), Test(after));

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
    public void AnAssertionTakenOutOfAnother_WasDeleted()
    {
        const string Body = "await expect(async () => { expect(one).toBe(1); expect(two).toBe(2); }).toPass();";

        TestComparison compared = Compare(Test(Body), Test(Body.Replace("expect(two).toBe(2);", string.Empty, StringComparison.Ordinal)));

        Assert.That(compared.Weakenings.Select(weakening => weakening.What), Has.One.EqualTo("an assertion was deleted: `expect(two).toBe(2)`"));
    }

    [Test]
    public void ALooserAssertionOverSeveralLines_WasLoosened()
    {
        Assert.That(Compare(Test("expect(total).toBe(5);"), Test("expect(total)\n.not\n.toBe(0);")).Weakenings.Single().What, Does.StartWith("an assertion was loosened"));
    }

    [Test]
    public void ATestThatNowSkipsItself_IsNowSkipped()
    {
        Assert.That(Compare(Test("expect(total).toBe(5);"), Test("ctx.skip(); expect(total).toBe(5);")).Weakenings.Single().What, Is.EqualTo("the test is now skipped"));
    }

    [Test]
    public void ASkipPutInTheirSetUp_IsSaid()
    {
        string before = "beforeEach((ctx) => { });\n" + Test("expect(total).toBe(5);");

        Assert.That(Compare(before, before.Replace("=> { }", "=> { ctx.skip(); }", StringComparison.Ordinal)).Weakenings.Single().What, Is.EqualTo("it may now skip tests that ran"));
    }

    [Test]
    public void TestsNamedByVariables_MovedToAnotherFile_IsNoWeakening()
    {
        const string source = "it(one, () => { expect(total).toBe(5); });\nit(two, () => { expect(count).toBe(0); });\n";

        Assert.That(new Theseus.Model.Projects.TestChanges([new TestFileChange("a/x.test.ts", source, string.Empty), new TestFileChange("b/x.test.ts", string.Empty, source)],
            [new ScriptTests()]).Compare().Weakenings, Is.Empty);
    }

    [TestCase("it.skipIf(isWindows)(")]
    [TestCase("it.runIf(isLinux)(")]
    public void ATestPutUnderACondition_IsNowSkipped(string opening)
    {
        string before = Test("expect(total).toBe(5);");

        Assert.That(Compare(before, before.Replace("it(", opening, StringComparison.Ordinal)).Weakenings.Single().What, Is.EqualTo("the test is now skipped"));
    }

    [TestCase("expectRow(page, 5);")]
    [TestCase("await assertRow(page, 5);")]
    public void ACallOfTheTestsOwnAssertionTakenOut_WasDeleted(string call)
    {
        Assert.That(Compare(Test(call), Test(string.Empty)).Weakenings.Single().What, Is.EqualTo($"an assertion was deleted: `{call.TrimEnd(';')}`"));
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

    [Test]
    public void ATestSkippedAlready_MovedToAnotherFile_IsNoWeakening()
    {
        string skipped = Test("expect(total).toBe(5);").Replace("it(", "it.skip(", StringComparison.Ordinal);

        TestComparison compared = new TestChanges([
            new TestFileChange("src/a/slow.test.ts", skipped, string.Empty),
            new TestFileChange("src/b/slow.test.ts", string.Empty, skipped),
        ], [new ScriptTests()]).Compare();

        Assert.That(compared.Weakenings, Is.Empty);
    }

    private static TestComparison Compare(string before, string after) => new TestChanges([new TestFileChange(Path, before, after)], [new ScriptTests()]).Compare();

    private static string Test(string body) => $"describe('basket', () => {{\n  it('adds up', () => {{\n    {body}\n  }});\n}});";
}
