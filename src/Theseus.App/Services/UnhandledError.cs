using System.Diagnostics;
using System.Reflection;
using Theseus.App.Controls.Selection;

namespace Theseus.App.Services;

/// <summary>An error nothing caught.</summary>
public sealed class UnhandledError(Exception error)
{
    private static readonly string Selection = typeof(PaneSelection).Namespace!;

    /// <summary>
    /// Whether it came from selecting text, in a pane or in a box of WPF's own. What a command run by a press does is not
    /// that, so the first code of Theseus's on the way out decides.
    /// </summary>
    public bool IsInSelectingText
    {
        get
        {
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

                if (name.StartsWith("System.Windows.Documents.TextEditor", StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
