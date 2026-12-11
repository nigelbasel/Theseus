using Theseus.Model.Primitives;

namespace Theseus.Model.Projects;

/// <summary>Everything Theseus keeps about a project's plan.</summary>
/// <param name="Id">Its id.</param>
/// <param name="Name">Its name: its home folder's.</param>
/// <param name="Title">Its title.</param>
public sealed record ProjectState(ProjectId Id, string Name, string Title)
{
    /// <summary>The shape of this record.</summary>
    public int SchemaVersion { get; init; } = 1;

    /// <summary>The method kit it follows.</summary>
    public string Kit { get; init; } = MethodKits.Current;

    /// <summary>The branch its workstreams branch from.</summary>
    public string PrimaryBranch { get; init; } = string.Empty;

    /// <summary>The records folders that predate the kit.</summary>
    public IReadOnlyList<string> BeforeKit { get; init; } = [];

    /// <summary>Prose under its title, word for word.</summary>
    public string Intro { get; init; } = string.Empty;

    /// <summary>The parts of its plan, in order.</summary>
    public IReadOnlyList<PlanSection> Sections { get; init; } = [];

    /// <summary>The first day its plan names.</summary>
    public DateOnly? EarliestDate { get; init; }

    /// <summary>The number the next id it gives takes.</summary>
    public int NextId { get; init; } = 1;

    /// <summary>Every change to it, oldest first.</summary>
    public IReadOnlyList<HistoryEntry> History { get; init; } = [];
}
