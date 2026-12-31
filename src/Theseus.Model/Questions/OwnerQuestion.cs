using System.Text.Json.Serialization;
using Theseus.Contracts;

namespace Theseus.Model.Questions;

/// <summary>
/// A question a session waits on the owner to answer (1.6). Asked with <c>ask_owner</c>, or guessed by the stop hook from a turn that ended asking in prose.
/// </summary>
/// <param name="SessionId">The session asking.</param>
/// <param name="Text">The question, one line.</param>
/// <param name="IsGuess">Whether the stop hook guessed it from prose rather than the session asking it outright.</param>
/// <param name="AskedUtc">When it was recorded.</param>
public sealed record OwnerQuestion(string SessionId, string Text, bool IsGuess, DateTimeOffset AskedUtc)
{
    /// <summary>The exchange format it was written in.</summary>
    public int FormatVersion { get; init; } = ExchangeFormat.Current;

    /// <summary>The answers the session offers, at most four; empty for an open question.</summary>
    public IReadOnlyList<string> Options { get; init; } = [];

    /// <summary>Why the session needs the answer, one line, or null.</summary>
    public string? Why { get; init; }

    /// <summary>Why it stopped, where the reason has a name of its own; null for any other question.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter<StopReason>))]
    public StopReason? StoppedBecause { get; init; }

    /// <summary>Why it is asked, its named reason first, or null when it said neither.</summary>
    [JsonIgnore]
    public string? Reasons
    {
        get
        {
            string said = $"{(StoppedBecause is { } stopped ? new StopReasonName(stopped).Sentence : string.Empty)} {Why}".Trim();

            return said.Length == 0 ? null : said;
        }
    }

    /// <summary>
    /// The owner's answer given on the board, kept until it is delivered to the session; null
    /// while it is still his to answer.
    /// </summary>
    public string? Answer { get; init; }

    /// <summary>When the owner answered it on the board, or null.</summary>
    public DateTimeOffset? AnsweredUtc { get; init; }

    /// <summary>Whether it still waits on the owner: asked or guessed, and not yet answered on the board.</summary>
    public bool IsOpen => AnsweredUtc is null;

    // A record compares a list by reference, so a question read again would never equal the one shown.
    public bool Equals(OwnerQuestion? other) => other is not null
        && (SessionId, Text, IsGuess, AskedUtc, FormatVersion, Why, Answer, AnsweredUtc)
            == (other.SessionId, other.Text, other.IsGuess, other.AskedUtc, other.FormatVersion, other.Why, other.Answer, other.AnsweredUtc)
        && StoppedBecause == other.StoppedBecause
        && Options.SequenceEqual(other.Options);

    public override int GetHashCode() => HashCode.Combine(SessionId, Text, AskedUtc, AnsweredUtc);
}
