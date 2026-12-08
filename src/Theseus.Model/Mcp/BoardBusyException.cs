namespace Theseus.Model.Mcp;

/// <summary>Work a tool queued on the board did not end within its patience; it finishes when the board is free.</summary>
public sealed class BoardBusyException : Exception
{
    /// <summary>Creates the exception.</summary>
    public BoardBusyException()
        : base("The board is busy; the change is queued and is made as soon as it is free.")
    {
    }

    /// <summary>Creates the exception with a message.</summary>
    public BoardBusyException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception with a message and its cause.</summary>
    public BoardBusyException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
