using System.IO;
using Theseus.Model.Projects;

namespace Theseus.App.ViewModels;

/// <summary>Opens the Records window on a piece of work or a proposal's brief, once what it shows has been read in the background.</summary>
/// <param name="background">Runs the reading, with a busy line naming it, and says when it failed.</param>
/// <param name="openPath">Opens a file or a folder in the program it belongs to.</param>
/// <param name="show">Shows the window.</param>
public sealed class RecordsOpening(UnwatchedReads background, Action<string> openPath, Action<RecordsViewModel> show)
{
    /// <summary>Opens a piece's records, with the document of this stage, or the file of this name, chosen when there is one.</summary>
    public void Open(PieceOfWork piece, string? stage)
    {
        ArgumentNullException.ThrowIfNull(piece);

        Read($"Opening the records of {piece.Title}…", () => new RecordsViewModel(piece, stage, openPath));
    }

    /// <summary>Opens a proposal's brief on its own.</summary>
    /// <param name="brief">The brief's path.</param>
    public void OpenBrief(string brief)
    {
        ArgumentNullException.ThrowIfNull(brief);

        string name = Path.GetFileName(Path.GetDirectoryName(brief)) ?? string.Empty;
        RecordEntry document = new("Brief", "What the proposing session asks the new workstream to do", StageNodeState.Done, brief) { StateText = "written" };

        Read($"Opening the brief of {name}…", () => new RecordsViewModel($"Brief: {name}", document, openPath));
    }

    private void Read(string what, Func<RecordsViewModel> read) => _ = background.Run(what, () =>
    {
        RecordsViewModel records = read();

        return () => show(records);
    });
}
