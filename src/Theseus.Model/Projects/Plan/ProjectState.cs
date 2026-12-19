using Theseus.Model.Primitives;

namespace Theseus.Model.Projects;

/// <summary>Everything Theseus keeps about a project's plan.</summary>
/// <param name="Name">Its name: its home folder's.</param>
public sealed record ProjectState(ProjectId Id, string Name, string Title)
{
    public int SchemaVersion { get; init; } = 1;

    public string Kit { get; init; } = MethodKits.Current;

    /// <summary>The branch its workstreams branch from.</summary>
    public string PrimaryBranch { get; init; } = string.Empty;

    /// <summary>The records folders that predate the kit.</summary>
    public IReadOnlyList<string> BeforeKit { get; init; } = [];

    /// <summary>Prose under its title, word for word.</summary>
    public string Intro { get; init; } = string.Empty;

    public IReadOnlyList<PlanSection> Sections { get; init; } = [];

    /// <summary>The first day its plan names.</summary>
    public DateOnly? EarliestDate { get; init; }

    /// <summary>The number the next id it gives takes.</summary>
    public int NextId { get; init; } = 1;

    /// <summary>Every change to it, oldest first.</summary>
    public IReadOnlyList<HistoryEntry> History { get; init; } = [];
}
