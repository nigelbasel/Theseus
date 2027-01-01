using Theseus.Model.Diagnostics;
using Theseus.Model.Trust;

namespace Theseus.App.ViewModels;

/// <summary>
/// Options › Folders, and the first-run step: the base folders Theseus keeps trusted, set once, and Undo (objective
/// 1.3f). There is no consent switch and no list of folders to click: choosing the base folders is the
/// consent, and anything outside them Claude Code asks about as usual. Each action takes effect at once, not at Save.
/// </summary>
public sealed class FolderTrustViewModel : ObservableObject
{
    private readonly BaseFolderTrust _base;
    private readonly PressesOnce _presses;
    private string _result = string.Empty;
    private bool _isUnderWay;

    /// <summary>Creates the section over the base folders.</summary>
    /// <param name="baseFolders">The base folders.</param>
    /// <param name="offThread">Runs work off the window's thread, saying what it does, and applies what it returns on it; null runs it in place.</param>
    public FolderTrustViewModel(BaseFolderTrust baseFolders, Func<string, Func<Action>, Task>? offThread = null)
    {
        _base = baseFolders;
        _presses = new PressesOnce(offThread ?? InPlace, new BackgroundLog());
        AddCommand = new Command(_ => Add(), _ => !_isUnderWay, this);
        ResetCommand = new Command(_ => Act("Putting the base folders back to their defaults…", Reset), _ => !_isUnderWay, this);
        UndoCommand = new Command(_ => Act("Taking back the folder trust…", Undo), _ => !_isUnderWay && (_base.Folders.Count > 0 || _base.Records.CanUndo), this);
    }

    /// <summary>
    /// Says what an action came to in the status bar too: the line under the section alone left the owner unable to tell
    /// whether anything had changed. Set by the shell; null says nothing more.
    /// </summary>
    public Action<string>? Said { get; set; }

    /// <summary>Asks the owner for a folder to add, or null when he cancels. Set by the app.</summary>
    public Func<string?>? ChooseFolder { get; set; }

    /// <summary>The base folders, one per line, or a line saying there are none.</summary>
    public string Folders => _base.Folders.Count == 0 ? "None: Claude Code asks about every folder as usual." : string.Join(Environment.NewLine, _base.Folders);

    /// <summary>What Theseus writes, and what it never trusts, said once.</summary>
    public string Explanation => _base.Explanation();

    /// <summary>What the last action came to, or empty.</summary>
    public string Result
    {
        get => _result;
        private set => Set(ref _result, value);
    }

    /// <summary>Whether the base folders are set, so the first-run step has nothing left to do.</summary>
    public bool IsSet => _base.Folders.Count > 0;

    /// <summary>Add…: a folder chosen by the owner becomes a base folder, unless it may never be one.</summary>
    public Command AddCommand { get; }

    /// <summary>Reset: the base folders go back to the projects folder's root and the worktrees folder.</summary>
    public Command ResetCommand { get; }

    /// <summary>Undo: takes back every record Theseus set and empties the base folders.</summary>
    public Command UndoCommand { get; }

    /// <summary>The folders a start into these would be asked about now, so the board can say so and expect the question.</summary>
    public IReadOnlyList<FolderTrustNeed> NeedsFor(IEnumerable<string> folders) => _base.Records.Needs(folders);

    /// <summary>Keeps the base folders trusted, at startup and before each launch.</summary>
    public BaseTrustOutcome Keep() => _base.Keep();

    /// <summary>Trusts the repositories under a base folder that a launch starts in or adds, just before it opens.</summary>
    public BaseTrustOutcome KeepLaunch(IEnumerable<string> folders) => _base.KeepLaunch(folders);

    /// <summary>Sets the defaults on an upgraded install; true when it did, for the one banner that says so.</summary>
    public bool SetDefaultsOnUpgrade() => _base.SetDefaultsOnUpgrade();

    /// <summary>Reads the base folders again, as Options opens.</summary>
    public void Load()
    {
        Result = string.Empty;
        RaiseState();
    }

    private Task Add()
    {
        if (ChooseFolder?.Invoke() is not { Length: > 0 } folder)
        {
            Tell("Nothing was changed.");

            return Task.CompletedTask;
        }

        return Act($"Adding {folder}…", () => Added(folder));
    }

    private string Added(string folder)
    {
        if (_base.Refusal(folder) is { } refusal)
        {
            return $"Not added: {refusal}.";
        }

        return _base.Add(folder) ? Trusted($"Added {folder}.") : $"{folder} is a base folder already.";
    }

    private string Reset()
    {
        _base.Reset();

        return Trusted("The base folders are back to their defaults.");
    }

    private string Undo() => _base.Undo().Message;

    private string Trusted(string said)
    {
        BaseTrustOutcome kept = _base.Keep();

        return kept.Failure ?? (kept.Trusted.Count == 0 ? said : $"{said} Trusted {string.Join(", ", kept.Trusted)} in Claude Code.");
    }

    // One press at a time, whichever it is: all three rewrite the same records.
    private async Task Act(string what, Func<string> action)
    {
        UnderWay(true);

        try
        {
            await _presses.Run("folder trust", what, () =>
            {
                string message = action();

                return () => Tell(message);
            }, why => Tell($"The folder trust could not be changed: {why}"));
        }
        finally
        {
            UnderWay(false);
        }
    }

    private void UnderWay(bool isUnderWay)
    {
        _isUnderWay = isUnderWay;
        RaiseState();
    }

    private static Task InPlace(string what, Func<Action> work)
    {
        work()();

        return Task.CompletedTask;
    }

    private void Tell(string message)
    {
        RaiseState();
        Result = message;
        Said?.Invoke(message);
        TheseusLog.Information("Folder trust: {Result}", message);
    }

    private void RaiseState()
    {
        Raise(nameof(Folders));
        Raise(nameof(IsSet));
    }
}
