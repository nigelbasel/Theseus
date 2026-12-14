using Theseus.Infrastructure.Persistence.Method;
using Theseus.Model.Method;
using Theseus.Model.Projects;
using Theseus.Tests.Architecture;

namespace Theseus.Tests.Method;

/// <summary>
/// Theseus applies the method in use: the Method folder setting's, else the installed plugin's. The copy built into
/// Theseus is used only where that method has no such file, or when no method is installed.
/// </summary>
[TestFixture]
public class MethodInUseTests
{
    private const string TeamRules = "# Coding rules\n\n## Our own rule\n\nWhy: the team decided.\n";
    private const string TeamStarter = "# <Project title>\n\nOur team's starter.\n";

    private string _team = null!;
    private string _plugin = null!;

    [SetUp]
    public void SetUp()
    {
        _team = Directory.CreateTempSubdirectory("theseus-team-method-").FullName;
        _plugin = Directory.CreateTempSubdirectory("theseus-plugin-method-").FullName;
        Directory.CreateDirectory(Path.Combine(_team, "method", "starter"));
        File.WriteAllText(Path.Combine(_team, "method", "coding-rules.md"), TeamRules);
        File.WriteAllText(Path.Combine(_team, "method", "starter", "project.md"), TeamStarter);
        Directory.CreateDirectory(Path.Combine(_plugin, "method"));
        File.WriteAllText(Path.Combine(_plugin, "method", "coding-rules.md"), "# Coding rules\n\n## The plugin's rule\n");
    }

    [TearDown]
    public void TearDown()
    {
        Directory.Delete(_team, recursive: true);
        Directory.Delete(_plugin, recursive: true);
    }

    private static MethodInUse Method(string setting, string? plugin)
    {
        MethodInUse method = new MethodInUse(new MethodFolder(() => setting, () => plugin), new MethodFolderText(), new BuiltInMethod());
        method.ReadAgain();

        return method;
    }

    private static string Repo(string path) => File.ReadAllText(Path.Combine(new SourceTree().Root, path));

    [Test]
    public void TheMethodFoldersCodingRules_AreTheOnesEveryReviewIsGiven()
    {
        string rules = Method(_team, _plugin).CodingRules;
        string brief = new ReviewBrief("Build the login", @"C:\home\work\login", "main", 1, [], rules).Text;

        Assert.That(brief, Does.Contain("## Our own rule"));
        Assert.That(brief, Does.Not.Contain("## Naming and structure"));
    }

    [Test]
    public void WithNoMethodFolder_TheInstalledPluginsCodingRules_AreUsed()
    {
        Assert.That(Method(string.Empty, _plugin).CodingRules, Does.Contain("## The plugin's rule"));
    }

    [Test]
    public void ANewProject_BeginsWithTheMethodFoldersStarter()
    {
        string project = ProjectStarter.Filled(new NewProjectDetails("shop", "The shop", string.Empty, string.Empty), Method(_team, null).StarterProject);

        Assert.That(project, Is.EqualTo("# The shop\n\nOur team's starter.\n"));
    }

    [Test]
    public void AFileTheMethodInUseLacks_ComesFromTheBuiltInCopy()
    {
        Assert.That(Method(_team, null).ProjectFormat, Is.EqualTo(Repo("method/project.md")));
    }

    [Test]
    public void WithNoMethodInstalled_TheBuiltInCopyIsUsed()
    {
        MethodInUse method = Method(string.Empty, null);

        Assert.That(method.CodingRules, Is.EqualTo(Repo("method/coding-rules.md").ReplaceLineEndings().Trim()));
        Assert.That(method.StarterProject, Is.EqualTo(Repo("method/starter/project.md")));
    }

    [Test]
    public void BeforeTheFirstRead_TheStarterIsTheBuiltInCopy_AndAReadBringsTheTeamsIn()
    {
        MethodInUse method = new MethodInUse(new MethodFolder(() => _team, () => null), new MethodFolderText(), new BuiltInMethod());

        Assert.That(method.StarterProject, Is.EqualTo(Repo("method/starter/project.md")));

        method.ReadAgain();

        Assert.That(method.StarterProject, Does.Contain("Our team's starter."));
    }
}
