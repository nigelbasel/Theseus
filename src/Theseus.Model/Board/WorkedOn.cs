namespace Theseus.Model.Board;

/// <summary>How recently a session of a card must have been open for the filter to keep the card.</summary>
public sealed record WorkedOn(string Label, TimeSpan? Period)
{
    public static WorkedOn AnyTime { get; } = new("Any time", null);

    public static IReadOnlyList<WorkedOn> Choices { get; } =
    [
        AnyTime,
        new("Last day", TimeSpan.FromDays(1)),
        new("Last 3 days", TimeSpan.FromDays(3)),
        new("Last week", TimeSpan.FromDays(7)),
        new("Last month", TimeSpan.FromDays(30)),
    ];

    public bool Narrows => Period is not null;

    public bool Admits(TimeSpan? sinceWorkedOn) => Period is not { } period || (sinceWorkedOn is { } since && since <= period);

    public override string ToString() => $"worked on in the {Label.ToLowerInvariant()}";
}
