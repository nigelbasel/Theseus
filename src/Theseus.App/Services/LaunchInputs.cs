using Theseus.Model.Domain;

namespace Theseus.App.Services;

/// <summary>
/// What a launch reads from the board, taken on the window's thread so the rest of the launch can run on any thread.
/// </summary>
/// <param name="Related">The related-workstreams paragraph a fresh session is given.</param>
/// <param name="RelatedSince">What changed in the card's links since a moment, from the links as they were taken.</param>
/// <param name="BranchRules">The branch rules granted to the card's project, or null.</param>
/// <param name="ReadableProjects">The projects that read when it was taken.</param>
/// <param name="RunMode">The mode the card runs in.</param>
/// <param name="Piece">The card's current piece of work in its project, for a headless run.</param>
/// <param name="IsLead">Whether the card leads its project.</param>
public sealed record LaunchInputs(
    string? Related,
    Func<DateTimeOffset, string?>? RelatedSince,
    string? BranchRules,
    IReadOnlySet<string>? ReadableProjects,
    RunMode RunMode,
    string? Piece,
    bool IsLead);
