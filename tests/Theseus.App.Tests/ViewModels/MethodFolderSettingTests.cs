using Theseus.App.ViewModels;
using Theseus.Model.Settings;

namespace Theseus.Tests.ViewModels;

/// <summary>Options' Method folder says where the method is read from when it is left empty.</summary>
[TestFixture]
public class MethodFolderSettingTests
{
    private string _folder = string.Empty;

    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(Path.GetTempPath(), "theseus-method-folder-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    [Test]
    public void LeftEmpty_ItSaysTheCopyThatComesWithTheseus()
    {
        SettingsViewModel panel = Opened(new SettingsStore(Path.Combine(_folder, "settings.json")));

        Assert.That(panel.MethodFolderValue, Is.EqualTo("The copy that comes with Theseus"));
    }

    [Test]
    public void LeftEmpty_WithATeamMarketplace_ItSaysTheTeamsPlugin()
    {
        SettingsStore store = new SettingsStore(Path.Combine(_folder, "settings.json"));
        store.Write(store.Read() with { MethodMarketplace = "team/method" });

        Assert.That(Opened(store).MethodFolderValue, Is.EqualTo("Your team's method plugin"));
    }

    [Test]
    public void Set_ItSaysTheFolder()
    {
        SettingsViewModel panel = Opened(new SettingsStore(Path.Combine(_folder, "settings.json")));

        panel.MethodFolder = @"  C:\clone ";

        Assert.That(panel.MethodFolderValue, Is.EqualTo(@"C:\clone"));
    }

    private static SettingsViewModel Opened(SettingsStore store)
    {
        SettingsViewModel panel = new SettingsViewModel(store, () => { });
        panel.OpenCommand.Execute(null);
        return panel;
    }
}
