namespace Theseus.Model.Projects;

/// <summary>A phase of the plan, with its objectives.</summary>
/// <param name="Id">Its id, which no renumbering changes.</param>
/// <param name="Number">Its number.</param>
/// <param name="Name">Its name.</param>
public sealed record Phase(string Id, int Number, string Name) : PlanSection
{
    /// <summary>Whether the owner put it off.</summary>
    public bool IsLater { get; init; }

    /// <summary>What passes its gate, in words.</summary>
    public string ExitGate { get; init; } = string.Empty;

    /// <summary>Prose above its objectives, word for word.</summary>
    public string Intro { get; init; } = string.Empty;

    /// <summary>Its objectives, in order.</summary>
    public IReadOnlyList<Objective> Objectives { get; init; } = [];
}
