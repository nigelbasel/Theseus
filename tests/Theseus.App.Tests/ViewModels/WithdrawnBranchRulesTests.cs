using Theseus.App.ViewModels;
using Theseus.Model.Projects;
using Theseus.Tests.Projects;

namespace Theseus.Tests.ViewModels;

/// <summary>Branch rules withdrawn before a project has its lead are not said when the lead is made later.</summary>
[TestFixture]
public class WithdrawnBranchRulesTests
{
    private const string Project = "ledger-export";

    [Test]
    public void RulesWithdrawn_AfterTheLeadCouldNotBeAdded_AreNotSaid_WhenTheProjectIsStarted()
    {
        HeldReads held = new();
        using TestProjectsFolder projects = TestProjectsFolder.Create();
        using ShellFixture fixture = new(new DateTimeOffset(2026, 12, 31, 9, 0, 0, TimeSpan.Zero));
        ShellViewModel shell = fixture.Shell;
        fixture.Settings.Settings = fixture.Settings.Settings with { ProjectsFolder = projects.Folder };
        shell.Refresh();
        shell.ReadOffThread = held.Run;
        shell.AskNewProject = (_, _, _) => new NewProjectDetails(Project, "Ledger export", "Export the ledger.", "me/ledger-export") { GrantBranchRules = true };
        shell.NewProjectCommand.Execute(null);
        held.LandOne();

        using (new FileStream(Path.Combine(projects.Home(Project), ProjectFile.FileName), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            held.LandAll();
        }

        Assert.That(shell.Notice, Does.Not.StartWith("Started"), "the lead was added");
        shell.Reconcile.Run();
        Assert.That(SpinWait.SpinUntil(() =>
        {
            held.LandAll();
            fixture.Dispatcher.RunAll();

            return shell.Board.ProjectCards.Any(each => each.Name == Project);
        }, TimeSpan.FromSeconds(10)), Is.True, "the project was never shown");
        ProjectCardViewModel card = shell.Board.ProjectCards.Single(each => each.Name == Project);
        shell.AskProjectProperties = properties =>
        {
            properties.GrantsBranchRules = false;

            return true;
        };
        card.PropertiesCommand!.Execute(null);
        held.LandAll();
        Assert.That(fixture.Settings.Settings.ProjectBranchRules, Is.Empty, "the rules were not withdrawn");
        List<string> said = [];
        shell.PropertyChanged += (_, changed) => said.Add(changed.PropertyName == nameof(ShellViewModel.Notice) ? shell.Notice : string.Empty);

        card.StartCommand!.Execute(null);
        held.LandAll();

        Assert.That(said, Has.Some.StartsWith("Started project"), "the project was not started");
        Assert.That(said, Has.None.Contains("without asking"));
    }
}
