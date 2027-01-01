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
        string[] permitted = Permitted(firstMayMerge: false);

        Assert.That(permitted, Is.Not.Empty);
        Assert.That(permitted, Has.All.Contains("me/may-merge").And.All.Contains("May merge").And.All.Not.Contains("Asks first"));
    }

    [Test]
    public void TheBranchRulesOfEach_AreSaid()
    {
        string[] permitted = Permitted(firstMayMerge: true);

        Assert.That(permitted, Has.Some.Contains("me/asks-first").And.Some.Contains("me/may-merge"));
    }

    private static string[] Permitted(bool firstMayMerge)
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

        shell.AskNewProject = (_, _, _) => new NewProjectDetails("asks-first", "Asks first", "Export the ledger.", "me/asks-first") { GrantBranchRules = firstMayMerge };
        shell.NewProjectCommand.Execute(null);
        shell.AskNewProject = (_, _, _) => new NewProjectDetails("may-merge", "May merge", "Import the ledger.", "me/may-merge") { GrantBranchRules = true };
        shell.NewProjectCommand.Execute(null);
        held.LandAll();

        return [.. said.Where(each => each.Contains("without asking", StringComparison.Ordinal))];
    }
}
