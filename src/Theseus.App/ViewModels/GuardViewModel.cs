using Theseus.Model.Diagnostics;
using Theseus.Model.Guards;
using Theseus.ViewModels.Primitives;

namespace Theseus.App.ViewModels;

/// <summary>
/// One guard in Options, Guards: its installed state, Install, Undo, and a missing hook entry added once its exact change
/// is shown.
/// Each acts at once.
/// </summary>
public sealed class GuardViewModel : ObservableObject
{
    private readonly GuardInstallation _installation;
    private GuardState _state;
    private string _result = string.Empty;
    private bool _isBusy;

    /// <summary>Creates the row over a guard in a Claude Code configuration folder.</summary>
    public GuardViewModel(GuardInstallation installation)
    {
        _installation = installation;
        _state = installation.State();
        InstallCommand = new AsyncCommand(_ => Act(_installation.Install, "Installing and checking it…", $"Installing and checking the {Name}…"), Failed, _ => !IsBusy, this);
        UndoCommand = new AsyncCommand(_ => Act(_installation.Undo, "Putting back the copies…", $"Putting back the {Name}'s copies…"), Failed, _ => !IsBusy && _state.CanUndo, this);
        AddHookCommand = new Command(_ => AddHook(), _ => !IsBusy && !_state.HookIsRegistered, this);
    }

    /// <summary>Runs what is done in the background, named on the busy line; set by the app.</summary>
    public ShownWork Work { get; init; } = ShownWork.Unshown;

    /// <summary>Asks the owner to agree to a change, shown in full; true to make it. Set by the app.</summary>
    public Func<string, bool>? ConfirmChange { get; set; }

    /// <summary>The guard's name, such as "trunk guard".</summary>
    public string Name => _installation.Definition.Name;

    /// <summary>The guard's name as its row's label, such as "Trunk guard".</summary>
    public string Title => _installation.Definition.Title;

    /// <summary>What the guard does, for its row.</summary>
    public string Explanation => _installation.Definition.Explanation + " It runs from Claude Code's settings, so it covers every session on this machine.";

    /// <summary>The guard's state, such as "Up to date".</summary>
    public string Line => _state.Line;

    /// <summary>Where the hook runs the guard from.</summary>
    public string GuardPath => _state.GuardPath;

    /// <summary>Whether Claude Code's settings run the guard; when not, no session is guarded by it.</summary>
    public bool HookIsMissing => !_state.HookIsRegistered;

    /// <summary>What the missing hook means, for the row.</summary>
    public string HookMissingLine => $"Claude Code's settings do not run the {Name}, so no session is guarded by it.";

    /// <summary>Whether the guard is installed, this Theseus's own, and run by Claude Code: the setup's step is then done.</summary>
    public bool IsReady => _state.IsReady;

    /// <summary>What the last action came to, or empty.</summary>
    public string Result
    {
        get => _result;
        private set => Set(ref _result, value);
    }

    /// <summary>True while Install or Undo runs; the row's other actions wait for it, since each changes the same files.</summary>
    public bool IsBusy
    {
        get => _isBusy;
        private set => Set(ref _isBusy, value);
    }

    /// <summary>Install: copies this Theseus's guard into place and checks it took.</summary>
    public AsyncCommand InstallCommand { get; }

    /// <summary>Undo: puts back the copies the last install replaced.</summary>
    public AsyncCommand UndoCommand { get; }

    /// <summary>Adds the missing hook entry, after showing the change.</summary>
    public Command AddHookCommand { get; }

    /// <summary>Reads the guard's state again, as Options opens.</summary>
    public void Load()
    {
        _state = _installation.State();
        Result = string.Empty;
        RaiseState();
    }

    // Installing runs the guard to check it, which a loaded machine can take a minute over, so it is never on the window's thread.
    private async Task Act(Func<GuardOutcome> act, string doing, string what)
    {
        IsBusy = true;
        Result = doing;
        try
        {
            Show(await Work.Run(what, act));
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void Failed(Exception failure) => Result = $"It could not be finished: {failure.Message}";

    private void AddHook()
    {
        if (_installation.HookEntryChange() is not { } change)
        {
            Load();

            return;
        }

        if (ConfirmChange?.Invoke(change) != true)
        {
            Result = "Nothing was changed.";

            return;
        }

        Show(_installation.AddHookEntry());
    }

    private void Show(GuardOutcome outcome)
    {
        _state = _installation.State();
        RaiseState();
        Result = outcome.Message;
        TheseusLog.Information("{Guard}: {Result}", Title, outcome.Message);
    }

    private void RaiseState()
    {
        Raise(nameof(Line));
        Raise(nameof(GuardPath));
        Raise(nameof(HookIsMissing));
        Raise(nameof(IsReady));
    }
}
