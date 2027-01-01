namespace Theseus.Model.Persistence;

/// <summary>Lines added to a log and waiting to be written to its file, each ended.</summary>
internal sealed class WaitingLines(string text, int count)
{
    public string Text => text;

    public int Count => count;

    /// <summary>Whether they were given up, the file having refused every attempt.</summary>
    public bool IsLost { get; set; }
}
