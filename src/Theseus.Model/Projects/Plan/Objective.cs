using System.Globalization;
using System.Text.Json.Serialization;

namespace Theseus.Model.Projects;

/// <summary>An objective of the plan.</summary>
/// <param name="Id">Its id, which no renumbering changes.</param>
/// <param name="Number">Its number, such as 1.2.</param>
/// <param name="Title">Its title.</param>
public sealed record Objective(string Id, string Number, string Title)
{
    /// <summary>Whether the owner put it off.</summary>
    public bool IsLater { get; init; }

    /// <summary>The round that added or reopened it.</summary>
    public int Round { get; init; } = 1;

    /// <summary>The pipelines it may follow; none while still to be chosen.</summary>
    public IReadOnlyList<PipelineKind> Pipelines { get; init; } = [];

    /// <summary>Prose under its title, word for word.</summary>
    public string Intro { get; init; } = string.Empty;

    /// <summary>What must be true for it to be met.</summary>
    public IReadOnlyList<Criterion> Criteria { get; init; } = [];

    /// <summary>The cards that work on it.</summary>
    public IReadOnlyList<Member> Members { get; init; } = [];

    /// <summary>The duties of its cards, one line each.</summary>
    public IReadOnlyList<string> Duties { get; init; } = [];

    /// <summary>Prose under its cards, word for word.</summary>
    public string Outro { get; init; } = string.Empty;

    /// <summary>Whether every one of its criteria is met, of at least one.</summary>
    [JsonIgnore]
    public bool IsDone => Criteria.Count > 0 && Criteria.All(criterion => criterion.IsMet);

    /// <summary>Its place in its phase.</summary>
    [JsonIgnore]
    public int Minor => int.Parse(Number[(Number.IndexOf('.', StringComparison.Ordinal) + 1)..], CultureInfo.InvariantCulture);

    /// <summary>It with criteria added after its own, and its placeholder for criteria gone when it had none.</summary>
    public Objective WithCriteriaAdded(IEnumerable<Criterion> criteria) => this with
    {
        Criteria = [.. Criteria, .. criteria],
        Intro = Criteria.Count == 0 ? WithoutPlaceholder(Intro) : Intro,
    };

    /// <summary>Its prose with the placeholder for criteria not yet written taken out.</summary>
    [JsonIgnore]
    public string IntroWithoutPlaceholder => WithoutPlaceholder(Intro);

    /// <summary>It with one criterion replaced.</summary>
    public Objective With(int index, Criterion criterion) => this with { Criteria = [.. Criteria.Select((each, at) => at == index ? criterion : each)] };

    private static string WithoutPlaceholder(string prose) =>
        string.Join('\n', prose.Split('\n').Select(line => line.TrimEnd().EndsWith(Project.CriteriaPlaceholder, StringComparison.Ordinal)
            ? line.TrimEnd()[..^Project.CriteriaPlaceholder.Length].TrimEnd()
            : line)).Trim('\n');
}
