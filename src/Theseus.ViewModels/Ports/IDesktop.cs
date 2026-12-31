namespace Theseus.ViewModels.Ports;

/// <summary>What the view models ask of the user's desktop: to open something in its own program, and to copy text.</summary>
public interface IDesktop
{
    /// <summary>Opens a file in its editor, a folder in Explorer or an address in the browser.</summary>
    void Open(string target);

    /// <summary>Opens a file in the program given.</summary>
    void OpenWith(string program, string file);

    /// <summary>Puts text on the clipboard; whether it took it.</summary>
    bool TryCopy(string text);
}
