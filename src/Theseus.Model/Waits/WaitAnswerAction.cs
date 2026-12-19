namespace Theseus.Model.Waits;

/// <summary>What one answer to a wait does when pressed (1.6b): the view wires each to the action that settles it.</summary>
public enum WaitAnswerAction
{
    /// <summary>Answers with one of the options offered: given to the session, or recorded as the project's decision.</summary>
    Choose,

    /// <summary>Asks the owner for an answer in his own words, then gives or records it as <see cref="Choose"/> does.</summary>
    OwnWords,

    /// <summary>Holds a criterion's ask until the next phase starts, under Later.</summary>
    NotNow,

    /// <summary>Opens what the owner reads before deciding: a plan, a report or a proposal, with its own Accept and Reject.</summary>
    ReadAndDecide,

    /// <summary>Records an acceptance the owner gave in a session's terminal.</summary>
    RecordAcceptance,

    /// <summary>Brings the card's terminal forward, where it waits for him.</summary>
    GoToTerminal,


    /// <summary>Lets a card Theseus paused for making no progress run again.</summary>
    LetItRun,

    /// <summary>Leaves a card paused, and keeps the wait out of the list until it is paused again.</summary>
    LeavePaused,

    /// <summary>Lets a session start a card the owner paused.</summary>
    AllowStart,

    /// <summary>Keeps a card the owner paused from being started by a session.</summary>
    KeepPaused,

    /// <summary>Chooses the objective a linked card serves.</summary>
    ChooseObjective,

    /// <summary>Opens Options at the spending limits.</summary>
    ChangeLimit,

    /// <summary>Removes the cards Theseus made that are not needed, after showing them.</summary>
    ClearUp,



    /// <summary>Gives the ask to the project's lead to chase.</summary>
    AskLead,


    /// <summary>Shows a card's runs, cost and how each ended, so it can be looked at before it is run again.</summary>
    OpenCard,

    /// <summary>Keep a card in the project the answer names, removing it from the others that name it.</summary>
    KeepInProject,

    /// <summary>Starts a step's stalled pass of review and tests again: its cards are planned afresh and started.</summary>
    StartChecksAgain,

    /// <summary>Drops a step's stalled pass of review and tests, so none is under way and it can be checked another way.</summary>
    ClearChecks,

    /// <summary>Ends the pause of a step whose review and tests did not settle, and starts another pass.</summary>
    RunChecksAgain,

    /// <summary>Closes the review and tests of a step that did not settle, for the owner's reason, and lets it finish.</summary>
    AcceptAsItStands,

    /// <summary>Ends the pause of a step whose review and tests did not settle, and gives it the owner's note to work on.</summary>
    SendBack,

    /// <summary>Stops a step whose review and tests did not settle, leaving it paused by the owner.</summary>
    StopCard,
}
