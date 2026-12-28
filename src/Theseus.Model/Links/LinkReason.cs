namespace Theseus.Model.Links;

/// <summary>A decision the owner gave a reason for, kept with the link whatever is decided after it.</summary>
/// <param name="AtUtc">When.</param>
/// <param name="Kind">What was decided.</param>
/// <param name="Reason">Why, exactly as typed.</param>
public sealed record LinkReason(DateTimeOffset AtUtc, LinkReasonKind Kind, string Reason)
{
    /// <summary>What was decided, in words.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string Decided => Kind switch
    {
        LinkReasonKind.SentBack => "Sent back",
        LinkReasonKind.AcceptedWithoutReport => "Accepted without a report",
        LinkReasonKind.NotNeeded => "Not needed",
        _ => "Marked satisfied",
    };
}
