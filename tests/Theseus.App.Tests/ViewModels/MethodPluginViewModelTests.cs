using Theseus.App.ViewModels;
using Theseus.Model.Setup;

namespace Theseus.Tests.ViewModels;

/// <summary>
/// The method marketplace and plugin, set in Options and the setup's tools step, and the install the tools step offers:
/// its commands shown first, run only when the owner agrees.
/// </summary>
[TestFixture]
public class MethodPluginViewModelTests
{
    private MemorySettingsStore _settings = new();
    private List<string> _ran = [];

    [SetUp]
    public void FreshSettings()
    {
        _settings = new MemorySettingsStore();
        _ran = [];
    }

    private MethodPluginViewModel Model(bool agrees)
    {
        return new MethodPluginViewModel(_settings,
            chosen => new PluginInstall(chosen, arguments =>
            {
                _ran.Add(string.Join(' ', arguments));

                return new ToolRun(true, string.Empty);
            }),
            run => Task.FromResult(run()))
        {
            ConfirmInstall = _ => agrees,
        };
    }

    [Test]
    public void LeftEmpty_ItOffersTheseussOwnMarketplace()
    {
        MethodPluginViewModel model = Model(agrees: true);

        Assert.That(model.MarketplaceValue, Does.StartWith("Theseus's own"));
        Assert.That(model.Commands, Does.Contain("claude plugin marketplace add nigelbasel/Theseus").And.Contain("claude plugin install agentic-factory"));
    }

    [Test]
    public void ATeamsMarketplace_IsKeptInTheSettings_AndIsWhatTheCommandsName()
    {
        MethodPluginViewModel model = Model(agrees: true);

        model.Marketplace = "team/method";
        model.Plugin = "team-method";

        Assert.That((_settings.Settings.MethodMarketplace, _settings.Settings.MethodPlugin), Is.EqualTo(("team/method", "team-method")));
        Assert.That(model.Commands, Does.Contain("claude plugin marketplace add team/method").And.Contain("claude plugin install team-method"));
    }

    [Test]
    public void TheMethodTheseusCarries_NeedsNoInstall_UntilATeamSetsItsOwn()
    {
        MethodPluginViewModel model = new(_settings, chosen => new PluginInstall(chosen, _ => new ToolRun(true, string.Empty)), run => Task.FromResult(run()))
        {
            IsCarried = chosen => chosen.IsTheseusOwn,
        };

        Assert.That((model.NeedsInstall, model.MarketplaceValue), Is.EqualTo((false, "Theseus's own: the sample method, which comes with Theseus")));

        model.Marketplace = "team/method";

        Assert.That(model.NeedsInstall, Is.True);
    }

    [Test]
    public void Declined_NothingIsRun()
    {
        MethodPluginViewModel model = Model(agrees: false);

        model.InstallCommand.Execute(null);

        Assert.That(_ran, Is.Empty);
        Assert.That(model.Result, Is.EqualTo("Nothing was installed."));
    }

    [Test]
    public void Agreed_BothCommandsRun_AndTheToolsAreReadAgain()
    {
        MethodPluginViewModel model = Model(agrees: true);
        bool readAgain = false;
        model.Installed = () => readAgain = true;

        model.InstallCommand.Execute(null);

        Assert.That(_ran, Is.EqualTo(new[] { "plugin marketplace add nigelbasel/Theseus", "plugin install agentic-factory" }));
        Assert.That(readAgain, Is.True);
        Assert.That(model.Result, Does.StartWith("agentic-factory is installed"));
    }
}
