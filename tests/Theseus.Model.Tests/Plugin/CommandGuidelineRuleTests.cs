namespace Theseus.Tests.Plugin;

/// <summary>
/// A change that adds or moves a command names the guideline it follows, and the review checks it: the method's implement
/// and review skills say so for any repo, and Theseus's own rubric for this one.
/// </summary>
[TestFixture]
public class CommandGuidelineRuleTests
{
    private static string Words(params string[] path) => string.Join(' ', File.ReadAllText(PluginScript.Full(Path.Combine(path))).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    [Test]
    public void TheImplementSkill_AsksForTheGuideline()
    {
        Assert.That(Words("plugin", "skills", "implement", "SKILL.md"),
            Does.Contain("A change that adds or moves a command (a menu item, a toolbar button, a shortcut) names the platform guideline it follows, by its URL"));
    }

    [Test]
    public void TheReviewSkill_MakesAMissingOrUnfollowedOneAFinding()
    {
        string review = Words("plugin", "skills", "review", "SKILL.md");

        Assert.That(review, Does.Contain("**A change that adds or moves a command** (a menu item, a toolbar button, a shortcut) names the platform guideline"));
        Assert.That(review, Does.Contain("A missing guideline, or one the change does not follow, is a finding."));
    }

    [Test]
    public void TheRubric_HasItsItem_WithItsSource()
    {
        string rubric = Words(".agents", "reviewer-rubric.md");
        int item = rubric.IndexOf("**R21. A change that adds or moves a command names the Windows guideline it follows.**", StringComparison.Ordinal);

        Assert.That(item, Is.GreaterThanOrEqualTo(0));
        Assert.That(rubric[item..], Does.Contain("*Breaks if*").And.Contain("2026-11-23"));
    }
}
