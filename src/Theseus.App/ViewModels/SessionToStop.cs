namespace Theseus.App.ViewModels;

/// <summary>A session one press of Stop covers, as the board knew it when it was pressed.</summary>
/// <param name="Step">What to ask, and where.</param>
/// <param name="StartedUtc">When the run it is in began, or null when that is not known.</param>
/// <param name="Status">What it said it was doing.</param>
/// <param name="IsHeadless">Whether it runs with no terminal, so is asked through the run itself.</param>
public sealed record SessionToStop(StopStep Step, DateTimeOffset? StartedUtc, string? Status, bool IsHeadless);
