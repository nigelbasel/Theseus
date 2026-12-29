using Theseus.App.ViewModels;
using Theseus.Model.Guards;

namespace Theseus.App.Tests.ViewModels;

/// <summary>While a guard's Install runs off the window's thread, the row's other actions wait for it.</summary>
[TestFixture]
public class GuardViewModelBusyTests
{
    private string _config = string.Empty;

    [SetUp]
    public void AConfigurationFolderWithoutTheHook()
    {
        _config = Path.Combine(Path.GetTempPath(), "theseus-guard-busy-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_config);
    }

    [TearDown]
    public void RemoveTheFolder() => Directory.Delete(_config, recursive: true);

    [Test]
    public async Task WhileInstallRuns_UndoAndAddHookWait_AndAreOfferedAgainOnceItEnds()
    {
        GuardViewModel row = new(new GuardInstallation(GuardCatalog.Holdout, _config, _config));

        Task installing = row.InstallCommand.ExecuteAsync(null);
        bool busyWhileInstalling = row.IsBusy;
        bool addHookWhileInstalling = row.AddHookCommand.CanExecute(null);
        bool undoWhileInstalling = row.UndoCommand.CanExecute(null);
        await installing;

        Assert.Multiple(() =>
        {
            Assert.That(busyWhileInstalling, Is.True);
            Assert.That(addHookWhileInstalling, Is.False);
            Assert.That(undoWhileInstalling, Is.False);
            Assert.That(row.IsBusy, Is.False);
            Assert.That(row.AddHookCommand.CanExecute(null), Is.True);
        });
    }
}
