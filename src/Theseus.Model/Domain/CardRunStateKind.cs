namespace Theseus.Model.Domain;

/// <summary>Where a card's session is between Start and Stop.</summary>
public enum CardRunStateKind
{
    /// <summary>No session, and none on its way.</summary>
    Stopped,

    /// <summary>Start was pressed and its session has not yet started or failed.</summary>
    Starting,

    /// <summary>Its session runs.</summary>
    Running,

    /// <summary>A stop was asked for and its session has not yet ended.</summary>
    Stopping,

    /// <summary>Its last start never reached a running session.</summary>
    FailedToStart,
}
