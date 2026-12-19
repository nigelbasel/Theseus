namespace Theseus.Model.Projects;

/// <summary>Where the owner was: the board, All projects, or a project with its lens and what was selected.</summary>
/// <param name="Project">The project's name, or null for the board and All projects.</param>
/// <param name="Lens">The lens: rounds and work, or objectives only; null outside a project.</param>
/// <param name="Selection">What was selected, by name (a piece, a stage as "piece/stage", an objective as "objective:n"), or null.</param>
/// <param name="IsAllProjects">Whether it is All projects.</param>
public sealed record ViewPlace(string? Project, string? Lens, string? Selection, bool IsAllProjects = false)
{
    /// <summary>The board.</summary>
    public static ViewPlace Board { get; } = new(null, null, null);

    /// <summary>All projects.</summary>
    public static ViewPlace AllProjects { get; } = new(null, null, null, true);

    /// <summary>Whether it is the board.</summary>
    public bool IsBoard => Project is null && !IsAllProjects;
}
