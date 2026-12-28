using Theseus.Model.Method;
using Theseus.Model.Settings;
using Theseus.Model.Setup;

namespace Theseus.App.ViewModels;

/// <summary>
/// Which marketplace the method plugin comes from and its name, as Options and the setup's tools step set them, and the
/// install the tools step offers: the two Claude Code commands shown first, run off the window's thread only when the owner
/// agrees.
/// </summary>
public sealed class MethodPluginViewModel : ObservableObject
{
    private readonly ISettingsStore _settings;
    private readonly Func<MethodMarketplace, PluginInstall> _install;
    private readonly Func<Func<string>, Task<string>> _offThread;
    private string _result = string.Empty;
    private bool _isInstalling;

    /// <summary>Creates the settings and the install.</summary>
    /// <param name="settings">Where the marketplace and plugin are kept.</param>
    /// <param name="install">The install for a marketplace and plugin.</param>
    /// <param name="offThread">Runs the install away from the window's thread.</param>
    public MethodPluginViewModel(ISettingsStore settings, Func<MethodMarketplace, PluginInstall> install, Func<Func<string>, Task<string>> offThread)
    {
        _settings = settings;
        _install = install;
        _offThread = offThread;
        InstallCommand = new Command(_ => _ = Install(), _ => !_isInstalling, this);
    }

    /// <summary>Asks the owner to agree to the commands, shown in full; true to run them. Set by the app.</summary>
    public Func<string, bool>? ConfirmInstall { get; set; }

    /// <summary>Whether Theseus carries this method plugin and gives it to its sessions itself; unset, it carries none.</summary>
    public Func<MethodMarketplace, bool>? IsCarried { get; init; }

    /// <summary>Whether the plugin must be installed in Claude Code: a team's own.</summary>
    public bool NeedsInstall => IsCarried?.Invoke(Chosen) != true;

    /// <summary>Told once an install has run, whatever came of it, so the tools are read again.</summary>
    public Action? Installed { get; set; }

    /// <summary>Shows the commands, then installs the plugin if the owner agrees.</summary>
    public Command InstallCommand { get; }

    /// <summary>The marketplace as typed; empty for Theseus's own.</summary>
    public string Marketplace
    {
        get => _settings.Read().MethodMarketplace;
        set
        {
            _settings.Write(_settings.Read() with { MethodMarketplace = value.Trim() });
            RaiseChoice();
        }
    }

    /// <summary>The plugin's name as typed; empty for the sample method's.</summary>
    public string Plugin
    {
        get => _settings.Read().MethodPlugin;
        set
        {
            _settings.Write(_settings.Read() with { MethodPlugin = value.Trim() });
            RaiseChoice();
        }
    }

    /// <summary>The marketplace as Options shows it.</summary>
    public string MarketplaceValue => string.IsNullOrWhiteSpace(Marketplace)
        ? NeedsInstall ? $"Theseus's own, {MethodMarketplace.TheseusSource}, with the sample method" : "Theseus's own: the sample method, which comes with Theseus"
        : Marketplace;

    /// <summary>The plugin's name as Options shows it.</summary>
    public string PluginValue => Chosen.Plugin;

    /// <summary>The marketplace and plugin in use, defaults filled in.</summary>
    public MethodMarketplace Chosen => new MethodMarketplace(Marketplace, Plugin);

    /// <summary>The commands the install runs, one to a line.</summary>
    public string Commands => _install(Chosen).Commands;

    /// <summary>What the last install came to, or empty.</summary>
    public string Result
    {
        get => _result;
        private set => Set(ref _result, value);
    }

    /// <summary>Whether an install is running.</summary>
    public bool IsInstalling
    {
        get => _isInstalling;
        private set => Set(ref _isInstalling, value);
    }

    /// <summary>Reads the settings again, after Options loads them.</summary>
    public void Reload() => RaiseChoice();

    private async Task Install()
    {
        PluginInstall install = _install(Chosen);

        if (ConfirmInstall?.Invoke(install.Commands) != true)
        {
            Result = "Nothing was installed.";

            return;
        }

        IsInstalling = true;
        Result = $"Installing {Chosen.Plugin} from {Chosen.Source}…";

        try
        {
            Result = await _offThread(install.Run);
        }
        catch (Exception exception)
        {
            Result = $"{Chosen.Plugin} was not installed: {exception.Message}";
        }
        finally
        {
            IsInstalling = false;
            Installed?.Invoke();
        }
    }

    private void RaiseChoice()
    {
        Raise(nameof(Marketplace));
        Raise(nameof(Plugin));
        Raise(nameof(MarketplaceValue));
        Raise(nameof(PluginValue));
        Raise(nameof(Chosen));
        Raise(nameof(Commands));
        Raise(nameof(NeedsInstall));
    }
}
