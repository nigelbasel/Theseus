using Theseus.App.Services;
using Theseus.Model.Domain;

namespace Theseus.App.ViewModels;

/// <summary>One card a press starts, with the launch that opens it and what its session is told from the board.</summary>
/// <param name="workstream">The card as it is started.</param>
/// <param name="carried">What waits to be told to the card's session, or null while an earlier start of the card is under way and has it.</param>
/// <param name="launch">The launch of the card given, which reads and writes files and starts the terminal.</param>
/// <param name="onTheWindowsThread">Whether the launch runs where it was asked for, as a headless run's does.</param>
public sealed class CardStart(Workstream workstream, CarriedAnswers? carried, Func<Workstream, LaunchOutcome> launch, bool onTheWindowsThread)
{
    /// <summary>The card as it is started, with what it took to tell its session once it has opened.</summary>
    public Workstream Workstream { get; private set; } = workstream;

    /// <summary>The session it last ran.</summary>
    public string? PreviousSession { get; } = workstream.LastSessionId;

    /// <summary>What it was told from the board with this start, which goes back to wait if the start fails.</summary>
    public string? TookTell { get; private set; }

    /// <summary>Whether the launch runs where it was asked for.</summary>
    public bool OnTheWindowsThread { get; } = onTheWindowsThread;

    /// <summary>
    /// Opens it, on any thread. What its last session was still to be told is given with this start instead, neither lost
    /// nor told twice.
    /// </summary>
    public LaunchOutcome Open()
    {
        TookTell = carried?.Take(Workstream);

        if (TookTell is { } told)
        {
            Workstream = Workstream with
            {
                StartInstruction = string.IsNullOrWhiteSpace(Workstream.StartInstruction)
                    ? told
                    : $"{Workstream.StartInstruction}{Environment.NewLine}{Environment.NewLine}{told}",
            };
        }

        return launch(Workstream);
    }
}
