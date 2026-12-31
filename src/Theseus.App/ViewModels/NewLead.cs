namespace Theseus.App.ViewModels;

/// <summary>A lead card just made, with why its row could not be written in its project, or null when it was.</summary>
public sealed record NewLead(WorkstreamCardViewModel Card, string Project, string Home, string? NotAdded);
