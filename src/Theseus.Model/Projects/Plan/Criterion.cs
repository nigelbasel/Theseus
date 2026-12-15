namespace Theseus.Model.Projects;

/// <summary>Something that must be true for an objective to be met.</summary>
/// <param name="Id">Its id, which no rewording changes.</param>
/// <param name="Text">What must be true.</param>
public sealed record Criterion(string Id, string Text)
{
    /// <summary>Whether it is met.</summary>
    public bool IsMet { get; init; }

    /// <summary>What shows it is met.</summary>
    public string? Evidence { get; init; }

    /// <summary>Whom it waits on and for what; null when it waits on no one.</summary>
    public string? Waiting { get; init; }

    /// <summary>Prose under it, word for word.</summary>
    public string After { get; init; } = string.Empty;

    /// <summary>What it waits on, read; null when it waits on no one.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public CriterionWaiting? Wait => Waiting is null ? null : CriterionWaiting.Parse($"{CriterionWaiting.Label} {Waiting}");

    /// <summary>
    /// It with another criterion folded into it: it keeps its own words, tick and evidence, and takes the other's tick and
    /// evidence only when it is not met and the other is.
    /// </summary>
    public Criterion Absorbing(Criterion other) => !IsMet && other is { IsMet: true }
        ? this with { IsMet = true, Evidence = other.Evidence, Waiting = null }
        : this;
}
