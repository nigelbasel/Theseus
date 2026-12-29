using Theseus.Model.Projects;

namespace Theseus.Tests.Projects.Checks;

/// <summary>A check that leaves the shared code of another script is excused only for a test that ran it.</summary>
[TestFixture]
public class ScriptSkipsThatLeaveSharedCodeTests
{
    private const string Check = "if (w) ctx.skip();";
    private const string Hook = "beforeEach((ctx) => { " + Check + " });\n";
    private const string Ready = "export function ready(ctx) { " + Check + " }\n";
    private const string UseDocker = "export function useDocker() { " + Hook + "}\n";
    private const string Said = "totals: the test is now skipped";

    [TestCase("import { ready as check } from './ready';\n", "check(ctx);")]
    [TestCase("const { ready: check } = require('./ready');\n", "check(ctx);")]
    [TestCase("import * as docker from './ready';\n", "docker.ready(ctx);")]
    public void IntoTheTestThatCalledIt_HoweverItWasImported_IsNoWeakening(string import, string call) =>
        Assert.That(Compare(("a.test.ts", import + It("totals", call), It("totals", Check)), ("ready.test.ts", Ready, "")), Is.Empty);

    [Test]
    public void IntoATestBesideTheOneThatCalledIt_IsSaidOfIt() => Assert.That(
        Compare(("a.test.ts", "import { ready } from './ready';\n" + It("empties", "ready(ctx);") + It("totals"), It("empties", Check) + It("totals", Check)), ("ready.test.ts", Ready, "")),
        Is.EqualTo(new[] { Said }));

    [Test]
    public void OutOfAFunctionCalledInItsDescribeBlock_IsNoWeakening() => Assert.That(
        Compare(("a.test.ts", Describe("useDocker();\n" + It("totals")), Describe(Hook + It("totals"))), ("docker.test.ts", UseDocker, "")), Is.Empty);

    [Test]
    public void OutOfAFunctionCalledInAnotherDescribeBlock_IsSaid() => Assert.That(
        Compare(("a.test.ts", Describe("useDocker();\n" + It("empties")) + It("totals"), It("totals", Check) + Describe(It("empties"))), ("docker.test.ts", UseDocker, "")),
        Is.EqualTo(new[] { Said }));

    [TestCase(Hook, true)]
    [TestCase(UseDocker, false)]
    public void OutOfAFileWithNoTest_IsNoWeakeningOnlyWhenItsHookRanForEveryTest(string setUp, bool ranForAll) => Assert.That(
        Compare(("a.test.ts", It("totals"), Hook + It("totals")), ("tests/setup.ts", setUp, "")), ranForAll ? Is.Empty : Is.EqualTo(new[] { Said }));

    private static string It(string name, string start = "") => $"it('{name}', (ctx) => {{ {start} expect(total).toBe(5); }});\n";

    private static string Describe(string body) => $"describe('basket', () => {{\n{body}}});\n";

    private static IEnumerable<string> Compare(params (string Path, string Before, string After)[] files) =>
        new TestChanges([.. files.Select(file => new TestFileChange(file.Path, file.Before, file.After))], [new ScriptTests()]).Compare()
            .Weakenings.Select(weakening => $"{weakening.Test}: {weakening.What}");
}
