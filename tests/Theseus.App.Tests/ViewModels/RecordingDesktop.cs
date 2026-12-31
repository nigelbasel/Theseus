using Theseus.ViewModels.Ports;

namespace Theseus.Tests.ViewModels;

/// <summary>A desktop that opens nothing and leaves the clipboard alone, and keeps what it was asked.</summary>
public sealed class RecordingDesktop : IDesktop
{
    /// <summary>What it was asked to open, in order.</summary>
    public List<string> Opened { get; } = [];

    /// <summary>The text it was asked to copy, in order.</summary>
    public List<string> Copied { get; } = [];

    /// <inheritdoc />
    public void Open(string target) => Opened.Add(target);

    /// <inheritdoc />
    public void OpenWith(string program, string file) => Opened.Add(file);

    /// <inheritdoc />
    public bool TryCopy(string text)
    {
        Copied.Add(text);

        return true;
    }
}
