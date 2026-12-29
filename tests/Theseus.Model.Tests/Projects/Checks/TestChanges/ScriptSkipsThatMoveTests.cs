using Theseus.Model.Projects;

namespace Theseus.Tests.Projects.Checks;

/// <summary>A check that skips a script's test is no weakening where it is only moved, and is one for a test that did not have it.</summary>
[TestFixture]
public class ScriptSkipsThatMoveTests
{
    private const string Check = "if (w) ctx.skip();";
    private const string Totals = "it('totals', (ctx) => { expect(total).toBe(5); });\n";
    private const string Hook = "beforeEach((ctx) => { " + Check + " });\n";

    [TestCase("function ready(ctx) { " + Check + " }\n")]
    [TestCase("const ready = (ctx) => { " + Check + " };\n")]
    [TestCase("const ready = async function (ctx) { " + Check + " };\n")]
    public void PulledOutOfTheOneTestThatHadIt_IntoAFunctionItCalls_IsNoWeakening(string function)
    {
        string other = Totals.Replace("totals", "empties", StringComparison.Ordinal);

        Assert.That(Compare(("a.test.ts", With(Check) + other, function + With("ready(ctx);") + other)), Is.Empty);
    }

    [Test]
    public void AHookMovedWithItsOnlyTest_IntoADescribeBlockOfAnotherFile_IsNoWeakening()
    {
        const string other = "it('empties', () => { expect(count).toBe(0); });\n";

        Assert.That(Compare(("a.test.ts", Hook + Totals, ""), ("b.test.ts", other, $"{other}describe('basket', () => {{\n{Hook}{Totals}}});\n")), Is.Empty);
    }

    [Test]
    public void ANewDescribeBlockWithItsOwnHook_BesideAnOldTest_IsNoWeakening()
    {
        string added = Totals.Replace("totals", "pulls", StringComparison.Ordinal);

        Assert.That(Compare(("a.test.ts", Totals, $"{Totals}describe('docker', () => {{\n{Hook}{added}}});\n")), Is.Empty);
    }

    [Test]
    public void ACheckAddedForANewTest_NamedAsSomethingElseAnOldTestUses_IsNoWeakening()
    {
        string old = With("page.ready();");
        string added = With("ready(ctx);").Replace("totals", "pulls", StringComparison.Ordinal);

        Assert.That(Compare(("a.test.ts", old, $"function ready(ctx) {{ {Check} }}\n{old}{added}")), Is.Empty);
    }

    [Test]
    public void AHookMovedToAFileOfOtherTests_IsSaidOfThem()
    {
        string other = Totals.Replace("totals", "empties", StringComparison.Ordinal);

        Assert.That(Compare(("a.test.ts", Hook + Totals, Totals), ("b.test.ts", "beforeEach(() => { });\n" + other, Hook + other)), Is.EqualTo(new[] { "empties: the test is now skipped" }));
    }

    [TestCase("ready(ctx);")]
    [TestCase("helpers.ready(ctx);")]
    public void OutOfAFunctionOfAnotherFile_IntoTheTestThatCalledIt_IsNoWeakening(string call) => Assert.That(
        Compare(("ready.test.ts", "export function ready(ctx) { " + Check + " }\n", ""), ("a.test.ts", With(call), With(Check))), Is.Empty);

    [Test]
    public void ANewDescribeBlockWhoseHookSkips_BesideOneWithAHookOfItsOwn_IsNoWeakening()
    {
        string old = "describe('basket', () => {\nbeforeEach(() => { start(); });\n" + Totals + "});\n";
        string added = "describe('docker', () => {\n" + Hook + Totals + "});\n";

        Assert.That(Compare(("a.test.ts", old, old + added)), Is.Empty);
    }

    [Test]
    public void OneTestsCheckOfTwo_PutInAHook_IsSaidOfTheOther()
    {
        string other = Totals.Replace("totals", "empties", StringComparison.Ordinal);

        Assert.That(Compare(("a.test.ts", With(Check) + other, Hook + Totals + other)), Is.EqualTo(new[] { "empties: the test is now skipped" }));
    }

    private static string With(string start) => Totals.Replace("=> { ", $"=> {{ {start} ", StringComparison.Ordinal);

    private static IEnumerable<string> Compare(params (string Path, string Before, string After)[] files) =>
        new TestChanges([.. files.Select(file => new TestFileChange(file.Path, file.Before, file.After))], [new ScriptTests()]).Compare()
            .Weakenings.Select(weakening => $"{weakening.Test}: {weakening.What}");
}
