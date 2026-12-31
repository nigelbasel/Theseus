using Theseus.App.ViewModels;
using Theseus.Model.Projects;
using Theseus.Tests.Projects;

namespace Theseus.Tests.ViewModels;

/// <summary>Two projects started one straight after the other are each told of on their own.</summary>
[TestFixture]
public class TwoNewProjectsAtOnceTests
{
    [Test]
    public void TheBranchRulesOfOne_AreNeverSaidOfTheOther()
    {
        HeldReads held = new();
        using TestProjectsFolder projects = TestProjectsFolder.Create();
        using ShellFixture fixture = new(new DateTimeOffset(2026, 12, 31, 9, 0, 0, TimeSpan.Zero));
        ShellViewModel shell = fixture.Shell;
        fixture.Settings.Settings = fixture.Settings.Settings with { ProjectsFolder = projects.Folder };
        shell.Refresh();
        shell.ReadOffThread = held.Run;
        List<string> said = [];
        shell.PropertyChanged += (_, changed) => said.Add(changed.PropertyName == nameof(ShellViewModel.Notice) ? shell.Notice : string.Empty);

        shell.AskNewProject = (_, _, _) => new NewProjectDetails("asks-first", "Asks first", "Export the ledger.", "me/asks-first");
        shell.NewProjectCommand.Execute(null);
        shell.AskNewProject = (_, _, _) => new NewProjectDetails("may-merge", "May merge", "Import the ledger.", "me/may-merge") { GrantBranchRules = true };
        shell.NewProjectCommand.Execute(null);
        held.LandAll();

        string[] permitted = [.. said.Where(each => each.Contains("without asking", StringComparison.Ordinal))];

        Assert.That(permitted, Is.Not.Empty);
        Assert.That(permitted, Has.All.Contains("may-merge").And.All.Not.Contains("project asks-first"));
    }
}
