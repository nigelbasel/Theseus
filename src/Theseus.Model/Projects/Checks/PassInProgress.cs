namespace Theseus.Model.Projects;

/// <summary>The pass under way, with whichever halves have reported: kept in <c>checks-pass.json</c> until both have.</summary>
/// <param name="Pass">Its number, from 1.</param>
/// <param name="Review">The reviewer's half, once reported.</param>
/// <param name="Tests">The tester's half, once reported.</param>
public sealed record PassInProgress(int Pass, ReviewHalf? Review = null, TestsHalf? Tests = null)
{
    /// <summary>The finished pass, once both halves are in; otherwise null.</summary>
    public CheckPass? Finished => Review is { } review && Tests is { } tests ? new CheckPass(Pass, review, tests) : null;

    /// <summary>What Theseus found when it compared the step's test files, which goes into the reviewer's half; null in a pass begun without it.</summary>
    public ComparedTests? ComparedTests { get; init; }

    /// <summary>Why a card of the pass could not be made or started, so nothing runs it until it is started again; null while it can run.</summary>
    public string? Stalled { get; init; }

    /// <summary>While none is under way: how many finished passes the owner let the step go on past, when he ran its checks again or sent it back.</summary>
    public int LetRunOnAfter { get; init; }

    /// <summary>While none is under way: why the step's review and tests were closed before they settled, beside any half the last pass had; null when they were not.</summary>
    public string? Closed { get; init; }

    /// <summary>Whether the last finished pass has not been acted on, so its building card has not been told its result.</summary>
    public bool IsUntold { get; init; }

    /// <summary>While none is under way: how many finished passes there were when the project's lead was given checks that did not settle; 0 when it was not.</summary>
    public int HandedToLeadAfter { get; init; }

    /// <summary>While none is under way: why the project's lead asks the owner to decide about checks that did not settle, in its words; null when it does not.</summary>
    public string? OwnerAsked { get; init; }
}
