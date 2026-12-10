namespace Theseus.Model.Persistence;

/// <summary>When a document's change reaches its file.</summary>
public enum Durability
{
    /// <summary>Written before the save returns, and the caller is told whether it was.</summary>
    Durable,

    /// <summary>
    /// Written in the background within half a second, or at once when Theseus closes: for a file every command saves, so
    /// the window never waits for the disk. A crash loses what is still waiting.
    /// </summary>
    Deferred,
}
