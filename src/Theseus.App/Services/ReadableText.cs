using System.IO;

namespace Theseus.App.Services;

/// <summary>Reads a file's text where an unreadable file is an ordinary answer.</summary>
public sealed class ReadableText
{
    /// <summary>The text, or null when the file is not there or cannot be read.</summary>
    public string? Of(string path)
    {
        try
        {
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }
        catch (Exception unreadable) when (unreadable is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
