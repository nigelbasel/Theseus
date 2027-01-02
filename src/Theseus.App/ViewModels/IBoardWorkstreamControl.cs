using Theseus.Model.Mcp;

namespace Theseus.App.ViewModels;

/// <summary>
/// What <see cref="IWorkstreamControl"/> asks for, as the board does it: each call is made on the window's thread and gives it
/// back while files, git and terminals are worked with. Each ends with why it could not be done, or null when it was.
/// </summary>
public interface IBoardWorkstreamControl
{
    /// <summary>Starts a card, resuming its conversation, with an instruction for this start only, or none.</summary>
    Task<string?> Start(string key, string? instruction, string caller);

    /// <summary>Sends a card's session the stop request; it ends after its current turn.</summary>
    Task<string?> Stop(string key, string caller);

    /// <summary>Stops a card if it runs and marks it paused by the caller, with the reason.</summary>
    Task<string?> Pause(string key, string caller, string? reason);

    /// <summary>Clears a pause the caller made and starts the card, with an instruction for this start only, or none.</summary>
    Task<string?> Resume(string key, string? instruction, string caller);
}
