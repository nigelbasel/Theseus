using Theseus.App.ViewModels;
using Theseus.Model.Projects;

namespace Theseus.Tests.ViewModels;

/// <summary>The Report window opens on the report's summary, which is what Accept waits for; the whole report is one press away.</summary>
[TestFixture]
public class ReportSummaryWindowTests
{
    private const string Report = "Delivers: 4.5.1\n\n# Report\n\n## Not done, skipped or worked around\n\nNo live run.\n";

    private static ReportWindowViewModel Window(bool hasSummary = true) =>
        new(new ReportToRead("lk-1", "Build", @"C:\work\REPORT.md", null, ["Build: Tests: 12 run, 0 failed"])
        {
            Summary = hasSummary ? text => new ReportSummary(text, [], ["Tests: 12 run, 0 failed"]) : null,
        }, _ => null, (_, _) => new SendBackOutcome(null, string.Empty), _ => { });

    [Test]
    public async Task Accept_IsOffered_AsSoonAsTheSummaryShows_WithNoScrolling()
    {
        ReportWindowViewModel window = Window();

        Assert.That(window.AcceptCommand.CanExecute(null), Is.False, "nothing shows yet");

        await window.LoadAsync(_ => Report);

        Assert.Multiple(() =>
        {
            Assert.That(window.IsSummary, Is.True);
            Assert.That(window.AcceptCommand.CanExecute(null), Is.True);
            Assert.That(window.Summary.Select(block => block.Text), Does.Contain("No live run."));
            Assert.That(window.HasChecks, Is.False, "the summary has the figures");
        });
    }

    [Test]
    public async Task TheFullReport_IsOnePressAway_AndBack()
    {
        ReportWindowViewModel window = Window();
        await window.LoadAsync(_ => Report);

        window.WholeCommand.Execute(null);

        Assert.That((window.IsWhole, window.IsSummary), Is.EqualTo((true, false)));

        window.SummaryCommand.Execute(null);

        Assert.That((window.IsWhole, window.IsSummary), Is.EqualTo((false, true)));
    }

    [Test]
    public async Task AReportWithNoSummary_OpensWhole()
    {
        ReportWindowViewModel window = Window(hasSummary: false);
        await window.LoadAsync(_ => Report);

        Assert.That((window.HasSummary, window.IsWhole, window.HasChecks), Is.EqualTo((false, true, true)));
    }
}
