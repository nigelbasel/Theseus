using System.Collections.Concurrent;

namespace Theseus.Model.Projects;

/// <summary>
/// Makes changes to each stored plan one at a time, on the caller's thread, so a tool's change never waits for the window's
/// thread. Until the board's reading of a project shows the last change, <see cref="Latest"/> gives the reading after it,
/// so the next change and every reader see the plan as it now is.
/// </summary>
public sealed class ProjectFileWrites(IProjectReadings projects)
{
    // One lock for each project, so a change to one never waits for a change to another.
    private readonly ConcurrentDictionary<string, object> _writing = new(StringComparer.OrdinalIgnoreCase);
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
    /// Applies a change to the plan as last changed over <paramref name="board"/> and gives the reading after it.
    /// Throws <see cref="ProjectEditRefusedException"/> when the plan refuses the change or it could not be saved.
    /// </summary>
    public ProjectFileReading Write(ProjectFileReading board, Action<Project> change)
    {
        ArgumentNullException.ThrowIfNull(board);

        lock (_writing.GetOrAdd(board.Name, _ => new object()))
        {
            ProjectFileReading reading;
            string? over;

            lock (_gate)
            {
                Ahead? before = _ahead.GetValueOrDefault(board.Name);
                reading = Latest(board)!;
                over = before is not null && ReferenceEquals(reading, before.Written) ? before.Over : board.Text;
            }

            ProjectFileReading result = projects.Change(reading, change);

            lock (_gate)
            {
                _ahead[board.Name] = new Ahead(over, result);
            }

            return result;
        }
    }

    private sealed record Ahead(string? Over, ProjectFileReading Written);
}
