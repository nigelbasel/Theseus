using Theseus.App.ViewModels;
using Theseus.Model.Repos;

namespace Theseus.Tests.ViewModels;

/// <summary>Whatever the shell opens or copies goes through the desktop it was given, so a test opens and copies nothing.</summary>
[TestFixture]
public class DesktopTests
{
    private ShellFixture _fixture = null!;

    private ShellViewModel Shell => _fixture.Shell;

    private List<string> Opened => _fixture.Desktop.Opened;

    [SetUp]
    public void SetUp()
    {
        _fixture = new ShellFixture(new DateTimeOffset(2026, 12, 30, 9, 0, 0, TimeSpan.Zero));
        _fixture.Card("forms");
        _fixture.Settings.Settings = _fixture.Settings.Settings with { JiraBaseUrl = "https://example.atlassian.net" };
        Shell.Reconcile.Run();
    }

    [TearDown]
    public void TearDown() => _fixture.Dispose();

    [Test]
    public void TheHelpMenu_OpensItsPagesInTheBrowser()
    {
        Shell.Help.OpenCommand.Execute("locks");
        Shell.OpenReleaseNotesCommand.Execute(null);

        Assert.That(Opened, Is.EqualTo(new[]
        {
            HelpViewModel.PageUrl("locks"),
            $"https://github.com/nigelbasel/Theseus/releases/tag/v{Shell.Version}",
        }));
    }

    [Test]
    public void ACardsJiraRow_OpensTheIssue()
    {
        WorkstreamCardViewModel card = Shell.Board.Card("forms")!;
        card.Workstream = card.Workstream with { JiraKeys = ["ABC-1"] };
        Shell.Board.Persist(card);
        Shell.Reconcile.Run();

        Shell.Board.Card("forms")!.JiraItems.Single().OpenCommand.Execute(null);

        Assert.That(Opened, Is.EqualTo(new[] { "https://example.atlassian.net/browse/ABC-1" }));
    }

    [Test]
    public void TheDayReport_IsWrittenInTheFolderGiven_AndItsButtonOpensThatFolder()
    {
        Shell.DayReport.OpenCommand.Execute(null);
        Shell.DayReport.OpenFolderCommand.Execute(null);

        Assert.That((Path.GetDirectoryName(Shell.DayReport.Path), File.Exists(Shell.DayReport.Path), Opened.Single()),
            Is.EqualTo((_fixture.Folders.Reports, true, _fixture.Folders.Reports)));
    }

    [Test]
    public void TheDataFolder_IsOpenedInExplorer()
    {
        Shell.OpenDataFolderCommand.Execute(null);

        Assert.That(Opened, Is.EqualTo(new[] { _fixture.Folders.Data }));
    }
}
