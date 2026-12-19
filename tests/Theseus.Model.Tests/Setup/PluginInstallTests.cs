using Theseus.Model.Method;
using Theseus.Model.Setup;

namespace Theseus.Tests.Setup;

/// <summary>The setup's install of the method plugin: Claude Code's two commands, in order, and what came of them.</summary>
[TestFixture]
public class PluginInstallTests
{
    private static readonly MethodMarketplace Team = new("team/method", "team-method");

    [Test]
    public void TheInstall_RunsTheMarketplaceAddThenThePluginInstall()
    {
        List<string> ran = [];

        new PluginInstall(Team, arguments =>
        {
            ran.Add(string.Join(' ', arguments));

            return new ToolRun(true, string.Empty);
        }).Run();

        Assert.That(ran, Is.EqualTo(new[] { "plugin marketplace add team/method", "plugin install team-method" }));
    }

    [Test]
    public void AMarketplaceAddedAlready_DoesNotStopTheInstall()
    {
        string said = new PluginInstall(Team, arguments => new ToolRun(arguments[1] == "install", "already added")).Run();

        Assert.That(said, Does.StartWith("team-method is installed from team/method"));
    }

    [Test]
    public void AFailedInstall_SaysWhatClaudeCodePrinted()
    {
        string said = new PluginInstall(Team, arguments => new ToolRun(false, arguments[1] == "install" ? "Plugin not found" : "Marketplace not reachable")).Run();

        Assert.That(said, Does.StartWith("team-method could not be installed from team/method"));
        Assert.That(said, Does.Contain("Marketplace not reachable").And.Contain("Plugin not found"));
    }

    [Test]
    public void TheCommandsShown_AreTheOnesRun()
    {
        Assert.That(new PluginInstall(Team, _ => new ToolRun(true, string.Empty)).Commands,
            Is.EqualTo($"claude plugin marketplace add team/method{Environment.NewLine}claude plugin install team-method"));
    }
}
