using Theseus.App.ViewModels;
using Theseus.Model.Setup;

namespace Theseus.Tests.ViewModels;

/// <summary>What Options shows beside Method folder.</summary>
[TestFixture]
public class MethodFolderSettingTests
{
    private static SettingsViewModel Options(bool carriesTheMethod)
    {
        MemorySettingsStore store = new MemorySettingsStore();

        return new SettingsViewModel(store, () => { })
        {
            MethodPlugin = new MethodPluginViewModel(store, chosen => new PluginInstall(chosen, _ => new ToolRun(true, string.Empty)), run => Task.FromResult(run()))
            {
                IsCarried = chosen => carriesTheMethod && chosen.IsTheseusOwn,
            },
        };
    }

    [Test]
    public void LeftEmpty_ItIsTheCopyThatComesWithTheseus()
    {
        Assert.That(Options(carriesTheMethod: true).MethodFolderValue, Is.EqualTo("The copy that comes with Theseus"));
    }

    [Test]
    public void SettingATeamsMarketplace_MakesItTheTeamsPluginAtOnce()
    {
        SettingsViewModel options = Options(carriesTheMethod: true);
        List<string?> raised = [];
        options.PropertyChanged += (_, changed) => raised.Add(changed.PropertyName);

        options.MethodPlugin!.Marketplace = "team/method";
        options.MethodPlugin.Plugin = "team-method";

        Assert.Multiple(() =>
        {
            Assert.That(options.MethodFolderValue, Is.EqualTo("The installed plugin's, team-method"));
            Assert.That(raised, Does.Contain(nameof(SettingsViewModel.MethodFolderValue)));
        });
    }

    [Test]
    public void WhenTheseusCarriesNoCopy_ItIsTheInstalledPlugins()
    {
        Assert.That(Options(carriesTheMethod: false).MethodFolderValue, Is.EqualTo("The installed plugin's, agentic-factory"));
    }

    [Test]
    public void AFolderChosen_IsShown()
    {
        SettingsViewModel options = Options(carriesTheMethod: true);

        options.MethodFolder = @"C:\clone";

        Assert.That(options.MethodFolderValue, Is.EqualTo(@"C:\clone"));
    }
}
