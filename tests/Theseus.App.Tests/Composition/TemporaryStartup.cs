using System.IO;
using System.Windows.Threading;
using Theseus.App.Composition;
using Theseus.App.ViewModels;
using Theseus.Model.Diagnostics;
using Theseus.Model.Persistence;
using Theseus.Model.Settings;

namespace Theseus.Tests.Composition;

internal static class TemporaryStartup
{
    public static StartupState Over(string root)
    {
        StepLog stepLog = new((_, _) => { }, (_, _) => { });
        ShellFolders folders = new(root, root, Sub(root, "claude"), Path.Combine(root, "claude.json"), Sub(root, "stops"),
            Sub(root, "tells"), Sub(root, "questions"), Sub(root, "prompts"), Sub(root, "projects"), Sub(root, "holdouts"),
            Path.Combine(root, "claude-settings.json"), Sub(root, "reports"));

        return new StartupState(null, Dispatcher.CurrentDispatcher, root, folders, new StepTimer(TimeProvider.System, stepLog), stepLog)
        {
            Current = TheseusSettings.Default with { PlanDirectory = Sub(root, "plans") },
            LauncherPath = Path.Combine(root, "Theseus.Launcher.exe"),
            Snapshots = new DataSnapshots(root),
        };
    }

    private static string Sub(string root, string name) => Directory.CreateDirectory(Path.Combine(root, name)).FullName;
}
