using Theseus.Model.Projects;

namespace Theseus.Tests.Projects.Checks;

/// <summary>What stands before a test does not hide it, and a file that makes no sense is said not to have been compared.</summary>
[TestFixture]
public class ScriptThatIsHardToReadTests
{
    private const string Path = "src/basket.test.tsx";
    private const string Later = "it('adds up', () => { expect(total).toBe(5); });";

    [TestCase("const text = `a ${many ? `(${n}` : ')'} b`;")]
    [TestCase("const text = `a ${/* ` */ name} b`;")]
    [TestCase("render(<p>Don't {name}</p>);")]
    [TestCase("const isQuote = text => /[\"'`(]/.test(text);")]
    [TestCase("function find() { return /\\(['\"]/; }")]
    [TestCase("const r = 1 + /[(]/.exec(x);")]
    [TestCase("if (isOpen(x)) /[(]/.exec(x);")]
    [TestCase("const node = <Row a={x} />; const more = '(';")]
    [TestCase("const share = i++ / 2 + (total) / 3; // it's (half")]
    [TestCase("const share = total / (count) / 2; // it's (half")]
    public void AnAssertionLoosenedAfterIt_IsFound(string before)
    {
        Assert.That(Compare($"{before}\n{Later}", $"{before}\n{Later.Replace("toBe(5)", "toBeDefined()", StringComparison.Ordinal)}").Weakenings.Single().What,
            Does.StartWith("an assertion was loosened"));
    }

    [TestCase("const text = `a;", "the template on line 1 does not end")]
    [TestCase("run({ a: 1 );", "a bracket on line 1 closes none")]
    [TestCase("run(() => {", "a bracket on line 1 is not closed")]
    [TestCase("/* why", "the comment on line 1 does not end")]
    public void AFileThatMakesNoSense_IsSaid(string opening, string why)
    {
        TestComparison compared = Compare(Later, $"{opening}\n{Later}");

        Assert.That(compared.Weakenings, Is.Empty);
        Assert.That(compared.NotCompared.Single(), Is.EqualTo($"{Path}: Theseus could not read it ({why})"));
    }

    [TestCase("src/basket.ts")]
    [TestCase("e2e/login.e2e.ts")]
    [TestCase("cypress/login.cy.ts")]
    public void AFileThatMakesNoSense_IsSaid_WhateverItsPath(string path)
    {
        const string opening = "run(() => {";
        TestComparison compared = Compare($"{opening}\n{Later}", $"{opening}\n{Later.Replace("toBe(5)", "toBeDefined()", StringComparison.Ordinal)}", path);

        Assert.That(compared.NotCompared.Single(), Does.StartWith($"{path}: Theseus could not read it ("));
    }

    private static TestComparison Compare(string before, string after, string path = Path) => new TestChanges([new TestFileChange(path, before, after)], [new ScriptTests()]).Compare();
}
