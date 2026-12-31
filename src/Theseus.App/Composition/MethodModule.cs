using System.ComponentModel;
using System.IO;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Theseus.App.Method;
using Theseus.App.Platform.Dispatching;
using Theseus.App.Services;
using Theseus.App.ViewModels;
using Theseus.Infrastructure.Persistence.Method;
using Theseus.Infrastructure.Platform.Tools;
using Theseus.Model.Instructions;
using Theseus.Model.Method;
using Theseus.Model.Settings;
using Theseus.Model.Setup;
using Theseus.ViewModels.Method;
using Theseus.ViewModels.Primitives;

namespace Theseus.App.Composition;

/// <summary>
/// The Method window: the method read from the folder Options names, or the method plugin's, opened from File, Method
/// or Ctrl+Shift+M through the command kept in the application's resources under <see cref="OpenKey"/>.
/// </summary>
public sealed class MethodModule(StartupState startup)
{
    /// <summary>The application resource holding the command that opens the Method window.</summary>
    public const string OpenKey = "OpenMethodWindow";

    private static readonly TimeSpan MethodReadEvery = TimeSpan.FromSeconds(30);

    private static readonly TimeSpan PluginUpdatePatience = TimeSpan.FromMinutes(2);

    private MethodWindow? _window;
    private IAsyncDisposable? _methodReads;

    /// <summary>
    /// Where the method is found, and the method files Theseus applies from it: the Method folder setting, else the
    /// plugin Theseus carries for the marketplace set, else that plugin as installed, else the copy built in; and what runs
    /// Claude Code to check and install it.
    /// </summary>
    public void Register(IServiceCollection services)
    {
        services.AddSingleton(_ => new BuiltInPlugin(Path.GetDirectoryName(startup.LauncherPath) ?? startup.Folders.Install, File.Exists));
        services.AddSingleton(provider =>
        {
            SettingsStore settings = provider.GetRequiredService<SettingsStore>();

            return new MethodFolder(() => settings.Read().MethodFolder,
                () => provider.GetRequiredService<BuiltInPlugin>().For(new MethodMarketplace(settings.Read()))
                      ?? InstalledPlugins.Read(startup.Folders.ClaudeConfig)
                          .FirstOrDefault(plugin => plugin.Name == new MethodMarketplace(settings.Read()).Plugin)?.InstallPath);
        });
        services.AddSingleton(provider => new MethodInUse(provider.GetRequiredService<MethodFolder>(), new MethodFolderText(), new BuiltInMethod()));
        services.AddSingleton<IToolRunner>(provider =>
            new ToolProcess(() => provider.GetRequiredService<SettingsStore>().Read().ClaudeExecutablePath));
    }

    /// <summary>
    /// Gives the plugin Theseus carries to each session it starts, and brings a team's own up to date once the board is
    /// interactive after an update of Theseus.
    /// </summary>
    public void WirePlugin(IServiceProvider services)
    {
        ShellViewModel shell = services.GetRequiredService<ShellViewModel>();
        SettingsStore settings = services.GetRequiredService<SettingsStore>();
        BuiltInPlugin carried = services.GetRequiredService<BuiltInPlugin>();
        services.GetRequiredService<LaunchCoordinator>().PluginDirectory = () => carried.For(new MethodMarketplace(settings.Read()));

        TeamPluginUpdate update = new TeamPluginUpdate(settings, AppVersion.Current, () => InstalledPlugins.Read(startup.Folders.ClaudeConfig),
            arguments => services.GetRequiredService<IToolRunner>().Run(ToolsCheck.Claude, arguments, PluginUpdatePatience));
        startup.WhenInteractive.Add(() =>
        {
            if (update.IsDue)
            {
                _ = shell.InBackground("Updating your team's method plugin…", () => update.Run() is { } failed ? () => shell.Warn(failed) : () => { });
            }
        });
    }

    /// <summary>
    /// Builds the window's model and puts its open command where the main window finds it, and keeps the method files the
    /// window's thread takes read in the background.
    /// </summary>
    public void Wire(IServiceProvider services)
    {
        ShellViewModel shell = services.GetRequiredService<ShellViewModel>();
        SettingsStore settings = services.GetRequiredService<SettingsStore>();
        MethodInUse method = services.GetRequiredService<MethodInUse>();
        _methodReads = shell.BusyLine.Work.Every("Reading the method…", TimeSpan.Zero, MethodReadEvery, method.ReadAgain);
        MethodFolderWatcher watcher = new MethodFolderWatcher(TimeSpan.FromMilliseconds(400));

        MethodViewModel model = new MethodViewModel(
            services.GetRequiredService<MethodFolder>(),
            new MethodReading(new MethodFolderFiles()),
            watcher,
            new WpfUiDispatcher(startup.Dispatcher),
            new MethodDesktop(shell.OpenFile, () => (Window?)_window ?? startup.App?.MainWindow),
            work => shell.BusyLine.Work.Run("Reading the method…", work),
            chosen => settings.Write(settings.Read() with { MethodFolder = chosen }));

        model.PropertyChanged += (_, changed) =>
        {
            if (changed.PropertyName == nameof(MethodViewModel.IsOpen) && !model.IsOpen)
            {
                _window?.Close();
            }
        };

        startup.App?.Resources[OpenKey] = new Command(_ => Open(model, settings));
    }

    private void Open(MethodViewModel model, SettingsStore settings)
    {
        model.OpenCommand.Execute(null);

        if (_window is not null)
        {
            _window.Activate();

            return;
        }

        _window = new MethodWindow(model, settings.Read().MethodWindow,
            placement => settings.Write(settings.Read() with { MethodWindow = placement }))
        {
            Owner = startup.App?.MainWindow,
        };
        _window.Closed += (_, _) =>
        {
            _window = null;
            model.IsOpen = false;
        };
        _window.Show();
    }
}
