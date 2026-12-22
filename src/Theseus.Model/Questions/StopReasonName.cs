namespace Theseus.Model.Questions;

/// <summary>A stop reason, as a session names it and as the user reads it.</summary>
public sealed class StopReasonName(StopReason reason)
{
    /// <summary>Every name a session can give.</summary>
    public static IReadOnlyList<string> All { get; } = [.. Enum.GetValues<StopReason>().Select(each => new StopReasonName(each).Said)];

    /// <summary>As a session gives it: "the spec and the tests disagree".</summary>
    public string Said => reason switch
    {
        StopReason.SpecAndTestsDisagree => "the spec and the tests disagree",
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "Every stop reason needs its words."),
    };

    /// <summary>As the user reads it.</summary>
    public string Sentence => $"It stopped because {Said}.";
}
