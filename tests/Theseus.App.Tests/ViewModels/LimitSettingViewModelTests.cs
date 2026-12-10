using Theseus.App.ViewModels;
using Theseus.Model.Settings;

namespace Theseus.Tests.ViewModels;

[TestFixture]
public class LimitSettingViewModelTests
{
    [Test]
    public void ARefusedValue_IsAskedForAgain_SayingWhy()
    {
        MemorySettingsStore store = new();
        Queue<string?> answers = new(["0.20", "0.75"]);
        List<string> asked = [];
        LimitSettingViewModel row = new(HeadlessLimitSettings.All.Single(setting => setting.Label == "Cost per run"), store, (_, label, _) =>
        {
            asked.Add(label);

            return answers.Dequeue();
        });

        row.ChangeCommand.Execute(null);

        Assert.That(asked, Has.Count.EqualTo(2));
        Assert.That(asked[0], Does.Not.Contain("cannot be used"));
        Assert.That(asked[1], Does.Contain("0.20").And.Contain("$0.50"));
        Assert.That(row.Value, Is.EqualTo("$0.75"));
    }
}
