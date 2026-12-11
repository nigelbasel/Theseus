using System.Diagnostics;
using System.Reflection;
using Theseus.App.Controls.Selection;

namespace Theseus.App.Services;

public sealed class UnhandledError(Exception error)
{
    private const string WpfEditor = "System.Windows.Documents.TextEditor";
    private static readonly string Selection = typeof(PaneSelection).Namespace!;

    public bool IsInSelectingText
    {
        get
        {
            // A press that selects text can also run a command, whose errors are not selection's: the innermost code decides.
            foreach (StackFrame frame in new StackTrace(error.GetBaseException()).GetFrames())
            {
                if (frame.GetMethod() is not MethodBase { DeclaringType: { } type })
                {
                    continue;
                }

                string name = type.FullName ?? string.Empty;

                if (name.StartsWith("Theseus.", StringComparison.Ordinal))
                {
                    return name.StartsWith(Selection + ".", StringComparison.Ordinal);
                }

                if (name.StartsWith(WpfEditor, StringComparison.Ordinal) && name.Length > WpfEditor.Length)
                {
                    return name[WpfEditor.Length..] is "Mouse" or "Selection";
                }
            }

            return false;
        }
    }
}
