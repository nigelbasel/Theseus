using Theseus.Model.Instructions;
using Theseus.Model.Settings;
using Theseus.Model.Setup;
using Theseus.Tests.ViewModels;

namespace Theseus.Tests.Setup;

/// <summary>A team's own method plugin is updated once after each update of Theseus.</summary>
[TestFixture]
public class TeamPluginUpdateTests
{
    private static readonly InstalledPlugin Installed = new("team-method", @"C:\plugins\team-method") { Marketplace = "team" };

    private MemorySettingsStore _settings = null!;
    private List<string> _ran = null!;

    [SetUp]
    public void SetUp()
    {
        _settings = new MemorySettingsStore();
        _settings.Settings = _settings.Settings with { MethodMarketplace = "team/method", MethodPlugin = "team-method" };
        _ran = [];
    }

    private TeamPluginUpdate Update(string version = "2026.12.28.1", string? fails = null, params InstalledPlugin[] installed) =>
        new(_settings, version, () => installed, arguments =>
        {
            string command = string.Join(' ', arguments);
            _ran.Add(command);

            return new ToolRun(fails is null || !command.Contains(fails, StringComparison.Ordinal), "network unreachable");
        });

    [Test]
    public void AfterAnUpdate_TheTeamsMarketplaceIsRefreshed_ThenItsPluginUpdated_Once()
    {
        Assert.That(Update(installed: Installed).Run(), Is.Null);
        Update(installed: Installed).Run();

        Assert.That(_ran, Is.EqualTo(new[] { "plugin marketplace update team", "plugin update team-method@team" }));
    }

    [Test]
    public void TheNextVersionOfTheseus_UpdatesItAgain()
    {
        Update(installed: Installed).Run();
        Update("2026.12.29.1", installed: Installed).Run();

        Assert.That(_ran, Has.Count.EqualTo(4));
    }

    [TestCase("marketplace update")]
    [TestCase("plugin update")]
    public void AFailure_IsSaidWithWhatClaudeCodePrinted_AndTriedAgainAtTheNextStart(string fails)
    {
        Assert.That(Update(fails: fails, installed: Installed).Run(), Does.Contain("team-method").And.Contain("network unreachable"));
        Assert.That(Update(installed: Installed).IsDue, Is.True);
    }

    [Test]
    public void TheseussOwnMethod_IsNeverUpdatedThisWay()
    {
        _settings.Settings = _settings.Settings with { MethodMarketplace = "", MethodPlugin = "" };

        Assert.That(Update(installed: Installed).Run(), Is.Null);
        Assert.That(_ran, Is.Empty);
    }

    [Test]
    public void APluginNotInstalled_IsLeftToTheSetup()
    {
        Assert.That(Update().Run(), Is.Null);
        Assert.That(_ran, Is.Empty);
    }
}
