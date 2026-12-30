namespace Theseus.App.ViewModels;

/// <summary>What one press of Stop did about one session.</summary>
public enum StopResult
{
    /// <summary>It is not running, so there was nothing to ask.</summary>
    Nothing,

    /// <summary>It has its request, and takes it when its turn ends.</summary>
    Asked,

    /// <summary>Its turn was cut short, so it takes the request now.</summary>
    Interrupted,

    /// <summary>Its request waits behind an answer it needs first; its terminal was brought forward.</summary>
    WaitsOnTheUser,

    /// <summary>Its request is written, but nothing could be typed to wake it.</summary>
    NotReached,

    /// <summary>The same, because its terminal runs as administrator.</summary>
    BlockedByElevation,

    /// <summary>It is a headless run already ending.</summary>
    Ending,

    /// <summary>It had been handed its request before this press.</summary>
    AlreadyHanded,

    /// <summary>No stop hook is installed, so the user pastes the request.</summary>
    ToPaste,

    /// <summary>The request could not be read or written.</summary>
    Failed,
}
