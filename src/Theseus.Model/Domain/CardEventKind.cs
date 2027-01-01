namespace Theseus.Model.Domain;

/// <summary>What a card event records. A line written before events had kinds reads as <see cref="Legacy"/>.</summary>
public enum CardEventKind
{
    Legacy,
    Created,
    Started,
    Stopped,
    Paused,
    Resumed,
    HandedIn,
    Answered,
    Duty,
    AskedToEnd,
    ToldToCarryOn,
    BreakerTripped,
    BreakerReset,

    /// <summary>Theseus woke its idle session, to say what blocks it.</summary>
    WokenIdle,

    /// <summary>Theseus reminded it to report work it had merged.</summary>
    RemindedToReport,

    /// <summary>A start of it launched, but opened no session.</summary>
    DidNotStart,

    /// <summary>Theseus removed its worktrees and its branch, all merged.</summary>
    ClearedUp,

    /// <summary>Theseus left its branch, and told the project's lead why.</summary>
    LeftUncleared,

    /// <summary>Theseus told it, as a project's lead, of a criterion nobody works on.</summary>
    ToldUnattended,

    /// <summary>A start of it left out folders it lists that no longer exist.</summary>
    FoldersLeftOut,
}
