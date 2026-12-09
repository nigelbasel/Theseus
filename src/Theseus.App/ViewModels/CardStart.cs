using Theseus.App.Services;
using Theseus.Model.Domain;

namespace Theseus.App.ViewModels;

/// <summary>One card a press starts, with what its start took from the board and the launch that opens it.</summary>
/// <param name="Workstream">The card as it is started.</param>
/// <param name="PreviousSession">The session it last ran.</param>
/// <param name="TookTell">What it was told from the board with this start, which goes back to wait if the start fails.</param>
/// <param name="Open">The launch, which reads and writes files and starts the terminal.</param>
/// <param name="OnTheWindowsThread">Whether the launch runs where it was asked for, as a headless run's does.</param>
public sealed record CardStart(Workstream Workstream, string? PreviousSession, string? TookTell, Func<LaunchOutcome> Open, bool OnTheWindowsThread);
