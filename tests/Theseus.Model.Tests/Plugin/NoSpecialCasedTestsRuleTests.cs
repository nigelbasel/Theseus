namespace Theseus.Tests.Plugin;

/// <summary>A building session is told not to special-case tests, by its skill and at its start.</summary>
[TestFixture]
public class NoSpecialCasedTestsRuleTests
{
    private const string Rule = "Do not special-case tests to make them pass";

    [Test]
    public void TheImplementSkill_SaysIt()
    {
        Assert.That(File.ReadAllText(PluginScript.Full("plugin/skills/implement/SKILL.md")), Does.Contain(Rule));
    }

    [Test]
    public void TheRulesASessionStartsWith_SayIt()
    {
        Assert.That(PluginScript.Run("plugin/scripts/session-rules.js", string.Empty, ""), Does.Contain(Rule));
    }

    [Test]
    public void TheImplementSkill_SaysToStopWhenTheSpecAndTheTestsDisagree()
    {
        Assert.That(File.ReadAllText(PluginScript.Full("plugin/skills/implement/SKILL.md")),
            Does.Contain("`stopped_because` \"the spec and the tests disagree\""));
    }

    [Test]
    public void TheReportSkill_AsksForTheSectionAReportIsRefusedWithout()
    {
        Assert.That(File.ReadAllText(PluginScript.Full("plugin/skills/report/SKILL.md")),
            Does.Contain("## Not done, skipped or worked around"));
    }
}
