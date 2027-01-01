using Theseus.App.ViewModels;
using Theseus.Model.Settings;

namespace Theseus.Tests.ViewModels;

/// <summary>A limit is asked for in a window that stays open while other settings change.</summary>
[TestFixture]
public class LimitAskedWhileSettingsChangeTests
{
    [Test]
    public void ASettingChangedWhileTheQuestionWasOpen_IsKept()
    {
        MemorySettingsStore store = new();
        LimitSettingViewModel row = new(HeadlessLimitSettings.All.Single(setting => setting.Label == "Cost per run"), store, (_, _, _) =>
        {
            store.Update(now => now with { JiraBaseUrl = "https://changed.test" });

            return "0.75";
        });

        row.ChangeCommand.Execute(null);

        Assert.That((row.Value, store.Settings.JiraBaseUrl), Is.EqualTo(("$0.75", "https://changed.test")));
    }
}
