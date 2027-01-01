using Theseus.Model.Projects;

namespace Theseus.App.ViewModels;

/// <summary>Opens the Records window on a piece of work, once its records have been read in the background.</summary>
/// <param name="background">Runs the reading, with a busy line naming it, and says when it failed.</param>
/// <param name="openPath">Opens a file or a folder in the program it belongs to.</param>
/// <param name="show">Shows the window.</param>
public sealed class RecordsOpening(UnwatchedReads background, Action<string> openPath, Action<RecordsViewModel> show)
{
    /// <summary>Opens a piece's records, with the document of this stage, or the file of this name, chosen when there is one.</summary>
    public void Open(PieceOfWork piece, string? stage)
    {
        ArgumentNullException.ThrowIfNull(piece);

        _ = background.Run($"Opening the records of {piece.Title}…", () =>
        {
            RecordsViewModel records = new(piece, stage, openPath);

            return () => show(records);
        });
    }
}
