using Theseus.Model.Persistence;

namespace Theseus.App.ViewModels;

/// <summary>Makes the saves the window asks for in the background, named on the busy line. Any other thread makes its own.</summary>
/// <param name="isWindows">Whether the calling thread is the window's.</param>
/// <param name="work">Runs the saves.</param>
public sealed class SavesOffWindow(Func<bool> isWindows, ShownWork work)
{
    /// <summary>Takes over a document's saves, each shown as <paramref name="what"/>.</summary>
    public void Take(SavesInTurn saves, string what)
    {
        ArgumentNullException.ThrowIfNull(saves);

        saves.Later = save =>
        {
            if (!isWindows())
            {
                return false;
            }

            _ = work.Run(what, save);

            return true;
        };
    }
}
