namespace Theseus.Model.Projects;

/// <summary>
/// Writes project files one at a time, on the caller's thread, so a tool's write never waits for the window's thread and a
/// reader never waits for the disk.
/// Until the board's reading of a project shows the last write, <see cref="Latest"/> gives the reading as written, so the
/// next write and every reader see the file as it now is.
/// </summary>
public sealed class ProjectFileWrites(IProjectRepository projects)
{
    private readonly object _writing = new();
    private readonly object _gate = new();
    private readonly Dictionary<string, Ahead> _ahead = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The newer of a board reading and the last write made over it.</summary>
    public ProjectFileReading? Latest(ProjectFileReading? board)
    {
        if (board is null)
        {
            return null;
        }

        lock (_gate)
        {
            if (!_ahead.TryGetValue(board.Name, out Ahead? ahead))
            {
                return board;
            }

            if (ReferenceEquals(board, ahead.Written) || string.Equals(ahead.Over, board.Text, StringComparison.Ordinal))
            {
                return ahead.Written;
            }

            _ahead.Remove(board.Name);

            return board;
        }
    }

    /// <summary>
    /// Applies an edit to the file as last written over <paramref name="board"/> and gives the reading as written.
    /// Throws <see cref="ProjectEditRefusedException"/> when the file changed under it.
    /// </summary>
    public ProjectFileReading Write(ProjectFileReading board, Func<string, string> edit)
    {
        ArgumentNullException.ThrowIfNull(board);

        lock (_writing)
        {
            ProjectFileReading reading;
            string? over;

            lock (_gate)
            {
                Ahead? before = _ahead.GetValueOrDefault(board.Name);
                reading = Latest(board)!;
                over = before is not null && ReferenceEquals(reading, before.Written) ? before.Over : board.Text;
            }

            string written = projects.Apply(reading, edit);
            ProjectFileReading result = ProjectFileReader.Read(reading.Name, written) with
            {
                Folder = reading.Folder,
                Text = written,
                Artefacts = reading.Artefacts,
            };

            lock (_gate)
            {
                _ahead[board.Name] = new Ahead(over, result);
            }

            return result;
        }
    }

    private sealed record Ahead(string? Over, ProjectFileReading Written);
}
