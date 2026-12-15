namespace Theseus.Model.Projects;

/// <summary>One change to a project.</summary>
/// <param name="At">When.</param>
/// <param name="By">Who made it: a card, or the owner.</param>
/// <param name="Kind">What kind of change.</param>
/// <param name="Subject">What it was about: an objective's number, a card, a text.</param>
public sealed record HistoryEntry(DateTimeOffset At, string By, ProjectChangeKind Kind, string Subject);
