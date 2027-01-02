using Theseus.Model.Persistence;

namespace Theseus.Model.Projects;

/// <summary>
/// The pieces of each project that were done when Theseus first read it knowing of lessons: none of them is ever asked
/// for lessons. A project not noted yet is asked for none at all.
/// </summary>
public sealed class DoneBeforeLessons
{
    private readonly Lock _reading = new();

    // The window's thread takes this one, so it is never held while the file is read.
    private readonly Lock _gate = new();
    private Dictionary<string, HashSet<string>>? _done;

    /// <summary>Creates the record over its file, which <see cref="Read"/> reads.</summary>
    public DoneBeforeLessons(string path, StoreHealth? health = null) =>
        Document = new JsonDocumentStore<Dictionary<string, List<string>>>(path, "the work done before lessons were asked for",
            StoreFailureMode.ReadOnly, health, durability: Durability.Deferred);

    /// <summary>The file, written in the background.</summary>
    public JsonDocumentStore<Dictionary<string, List<string>>> Document { get; }

    /// <summary>Reads the file, the first time it is asked to. Until then nothing is asked for lessons and nothing is noted.</summary>
    public void Read()
    {
        lock (_reading)
        {
            if (IsRead)
            {
                return;
            }

            Dictionary<string, List<string>> noted = Document.Load() ?? [];

            if (Document.IsUnreadable)
            {
                return;
            }

            Dictionary<string, HashSet<string>> done = ByName(noted);

            lock (_gate)
            {
                _done = done;
            }
        }
    }

    /// <summary>Whether a piece is asked for its lessons.</summary>
    public bool AsksFor(string project, string piece)
    {
        lock (_gate)
        {
            return _done?.GetValueOrDefault(project) is { } before && !before.Contains(piece);
        }
    }

    /// <summary>Notes, for each project not noted yet, the pieces already done; one whose session still works on accepted work counts.</summary>
    public void Note(IEnumerable<BoardProject> projects)
    {
        ArgumentNullException.ThrowIfNull(projects);

        lock (_gate)
        {
            if (_done is null)
            {
                return;
            }

            List<BoardProject> unnoted = [.. projects.Where(project => !_done.ContainsKey(project.Name))];

            foreach (BoardProject project in unnoted)
            {
                _done[project.Name] = project.Pieces.Where(IsDone).Select(piece => piece.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            }

            if (unnoted.Count > 0)
            {
                Document.Save(_done.ToDictionary(project => project.Key, project => project.Value.Order(StringComparer.Ordinal).ToList()));
            }
        }
    }

    private bool IsRead
    {
        get
        {
            lock (_gate)
            {
                return _done is not null;
            }
        }
    }

    private static bool IsDone(PieceOfWork piece) => piece.IsAccepted || piece.IsObjectiveDone || piece.Status.State == StageNodeState.Done;

    private static Dictionary<string, HashSet<string>> ByName(Dictionary<string, List<string>> noted) =>
        noted.ToDictionary(project => project.Key, project => project.Value.ToHashSet(StringComparer.OrdinalIgnoreCase), StringComparer.OrdinalIgnoreCase);
}
