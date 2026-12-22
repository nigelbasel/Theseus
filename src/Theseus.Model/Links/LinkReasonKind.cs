namespace Theseus.Model.Links;

/// <summary>What the owner decided about a link when they gave a reason.</summary>
public enum LinkReasonKind
{
    /// <summary>Its document was sent back.</summary>
    SentBack,

    /// <summary>It was accepted though no document was handed in.</summary>
    AcceptedWithoutReport,

    /// <summary>Its document is no longer asked for.</summary>
    NotNeeded,

    /// <summary>It was marked satisfied.</summary>
    MarkedSatisfied,
}
