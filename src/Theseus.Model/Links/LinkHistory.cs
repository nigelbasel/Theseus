using System.Collections.ObjectModel;

namespace Theseus.Model.Links;

/// <summary>Every decision about a link that the owner gave a reason for, oldest first. Two that say the same are equal.</summary>
public sealed class LinkHistory : Collection<LinkReason>, IEquatable<LinkHistory>
{
    /// <summary>A history with nothing in it.</summary>
    public LinkHistory()
    {
    }

    private LinkHistory(IList<LinkReason> reasons) : base(reasons)
    {
    }

    /// <summary>This history and one more decision.</summary>
    public LinkHistory With(LinkReason reason) => new([.. this, reason]);

    /// <inheritdoc />
    public bool Equals(LinkHistory? other) => other is not null && this.SequenceEqual(other);

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as LinkHistory);

    /// <inheritdoc />
    public override int GetHashCode() => this.Aggregate(0, HashCode.Combine);
}
