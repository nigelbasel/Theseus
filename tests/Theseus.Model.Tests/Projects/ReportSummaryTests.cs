using Theseus.Model.Links;
using Theseus.Model.Projects;

namespace Theseus.Tests.Projects;

/// <summary>What a report is accepted from: what it claims, what it left out, what was decided, and Theseus's own figures.</summary>
[TestFixture]
public class ReportSummaryTests
{
    private static readonly ReportedCriterion[] Plan =
    [
        new("4.5", 1, "The rule is written down.", "Builders say"),
        new("4.5", 2, "A report says what was not done.", "Builders say"),
    ];

    private const string Report = """
        Delivers: 4.5.1, 4.5.2, 4.5.9

        # Report

        ## Not done, skipped or worked around

        - The Python tests: no reader for them.

        ## Decided without the owner

        - The box is ten lines.

        ## How it works

        At length.
        """;

    [Test]
    public void ItSaysTheFourThings_InOrder_WithTheCriteriaInThePlansWords()
    {
        Assert.That(new ReportSummary(Report, Plan, ["Build: Review: 2 passes, 3 findings, all fixed"]).Text.ReplaceLineEndings("\n"), Is.EqualTo("""
            ## Criteria claimed

            - 4.5.1: The rule is written down.
            - 4.5.2: A report says what was not done.
            - 4.5.9: the plan has no such criterion

            ## Not done, skipped or worked around

            - The Python tests: no reader for them.

            ## Decided without you

            - The box is ten lines.

            ## Review and tests

            - Build: Review: 2 passes, 3 findings, all fixed


            """.ReplaceLineEndings("\n")));
    }

    [Test]
    public void APartTheReportLacks_SaysSo()
    {
        string text = new ReportSummary("# Report\n\nAll done.\n", Plan, []).Text;

        Assert.Multiple(() =>
        {
            Assert.That(text, Does.Contain("The report names no criteria."));
            Assert.That(text, Does.Contain("The report does not say what was not done."));
            Assert.That(text, Does.Contain("The report does not say what was decided without you."));
            Assert.That(text, Does.Contain("Theseus has no review or test figures for this work."));
        });
    }
}
