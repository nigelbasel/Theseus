namespace Theseus.Model.Projects;

/// <param name="By">Who made it: a card, or the owner.</param>
/// <param name="Subject">What it was about: an objective's number, a card, a text.</param>
public sealed record HistoryEntry(DateTimeOffset At, string By, ProjectChangeKind Kind, string Subject);
