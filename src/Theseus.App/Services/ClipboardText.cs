using System.Windows;
using Theseus.Model.Diagnostics;

namespace Theseus.App.Services;

/// <summary>Puts text on the clipboard, or says it could not.</summary>
public sealed class ClipboardText
{
    public const string CouldNot = "Not copied: another program has the clipboard open. Try again.";

    private readonly Action<string> _put;

    public ClipboardText(Action<string> put) => _put = put;

    /// <summary>The desktop's own clipboard, shared with every other application.</summary>
    public static ClipboardText Desktop { get; } = new(Clipboard.SetText);

    /// <summary>
    /// Copies text, reporting failure rather than throwing. The clipboard is shared with every other application on the
    /// desktop and any of them can be holding it open at the moment we ask.
    /// </summary>
    public bool TryCopy(string text)
    {
        try
        {
            _put(text);

            return true;
        }
        catch (Exception exception)
        {
            TheseusLog.Warning(exception, "The clipboard would not take the text");

            return false;
        }
    }
}
