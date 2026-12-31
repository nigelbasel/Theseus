using Theseus.Model.Projects;

namespace Theseus.Tests.Projects;

/// <summary>What a report back must say before it can be filed.</summary>
[TestFixture]
public class ReportSectionsTests
{
    [TestCase("Not done, skipped or worked around")]
    [TestCase("Not done, and why")]
    public void AReportWithTheSection_IsComplete(string heading)
    {
        ReportSections report = new($"# Report\n\n## {heading}\n\n- The import: the feed was down.\n\n## Next\n\nNothing.");

        Assert.That(report.WhyIncomplete, Is.Null);
        Assert.That(report.NotDone, Is.EqualTo("- The import: the feed was down."));
    }

    [Test]
    public void AReportWithoutTheSection_IsRefused_NamingIt()
    {
        Assert.That(new ReportSections("# Report\n\n## Summary\n\nAll done.").WhyIncomplete,
            Does.Contain("has no \"Not done, skipped or worked around\" section"));
    }

    [TestCase("")]
    [TestCase("<!-- say what you left out -->\n")]
    public void AnEmptySection_IsRefused_SayingNothingIsUnderIt(string under)
    {
        Assert.That(new ReportSections($"## Not done, skipped or worked around\n\n{under}\n## Next\n\nMore.").WhyIncomplete,
            Does.Contain("nothing is written under its \"Not done, skipped or worked around\" heading"));
    }

    [Test]
    public void NothingWrittenAsAWord_IsAnAnswer()
    {
        Assert.That(new ReportSections("## Not done, skipped or worked around\n\nNothing").WhyIncomplete, Is.Null);
    }

    [Test]
    public void AHeadingInsideACodeBlock_IsNotTheSection()
    {
        Assert.That(new ReportSections("```markdown\n## Not done, skipped or worked around\nNothing\n```").WhyIncomplete, Is.Not.Null);
    }

    [Test]
    public void ASectionsSubheadings_ArePartOfIt()
    {
        ReportSections report = new("## Not done, skipped or worked around\n\n### Skipped\n\nThe slow test.\n\n## Next");

        Assert.That(report.NotDone, Does.Contain("### Skipped").And.Contain("The slow test."));
    }
}
