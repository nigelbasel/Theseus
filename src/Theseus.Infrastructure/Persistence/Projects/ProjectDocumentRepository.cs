using Theseus.Model.Persistence;
using Theseus.Model.Primitives;
using Theseus.Model.Projects;

namespace Theseus.Infrastructure.Persistence.Projects;

/// <summary>Keeps the list of projects in one document, and each project's plan in one of its own.</summary>
/// <param name="health">Told when a document cannot be read or written.</param>
public sealed class ProjectDocumentRepository(DataFiles files, StoreHealth health) : IProjectRepository
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, string> _paths = new(StringComparer.Ordinal);
    private readonly Dictionary<string, JsonDocumentStore<ProjectState>> _plans = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (DateTime Written, long Length)?> _openedAt = new(StringComparer.Ordinal);
    private readonly JsonDocumentStore<ProjectList> _list =
        new(files.Claim("projects.json"), "the list of projects", StoreFailureMode.ReadOnly, health);

    /// <inheritdoc />
    public string? Problem
    {
        get
        {
            _list.Load();

            return _list.IsUnreadable ? $"the list of projects, {_list.FilePath}, does not read" : null;
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<ListedProject> List() => _list.Load()?.Projects ?? [];

    /// <inheritdoc />
    public bool Put(ListedProject project)
    {
        ArgumentNullException.ThrowIfNull(project);

        lock (_gate)
        {
            return Problem is null && _list.Save(new ProjectList([.. List().Where(each => each.Id != project.Id), project]));
        }
    }

    /// <inheritdoc />
    public Project? Load(ProjectId id) => Plan(id).Load() is { } state ? new Project(state) : null;

    /// <inheritdoc />
    public bool Save(Project project)
    {
        ArgumentNullException.ThrowIfNull(project);

        return Plan(project.Id).Save(project.State);
    }

    /// <inheritdoc />
    public void Reopen(ProjectId id)
    {
        ArgumentNullException.ThrowIfNull(id);

        lock (_gate)
        {
            // A plan that does not read is kept aside each time it is opened, so it is opened again only once it has changed.
            if (_paths.TryGetValue(id.Value, out string? path) && _openedAt.GetValueOrDefault(id.Value) != Stamp(path))
            {
                _plans.Remove(id.Value);
            }
        }
    }

    /// <inheritdoc />
    public bool SetAside(ProjectId id)
    {
        lock (_gate)
        {
            if (Plan(id).File.StartEmpty() is not null)
            {
                return false;
            }

            _plans.Remove(id.Value);

            return true;
        }
    }

    /// <inheritdoc />
    public bool HasBackup(ProjectId id)
    {
        Load(id);

        return Plan(id).File.HasUsableBackup;
    }

    /// <inheritdoc />
    public bool RestoreBackup(ProjectId id)
    {
        if (!HasBackup(id) || Plan(id).File.RestoreBackup() is not null)
        {
            return false;
        }

        lock (_gate)
        {
            _plans.Remove(id.Value);
        }

        return Load(id) is not null;
    }

    private JsonDocumentStore<ProjectState> Plan(ProjectId id)
    {
        ArgumentNullException.ThrowIfNull(id);

        lock (_gate)
        {
            if (!_plans.TryGetValue(id.Value, out JsonDocumentStore<ProjectState>? plan))
            {
                if (!_paths.TryGetValue(id.Value, out string? path))
                {
                    path = files.Claim(Path.Combine("projects", $"{id}.json"));
                    Directory.CreateDirectory(Path.GetDirectoryName(path) ?? throw new InvalidOperationException($"{path} is not in a folder"));
                    _paths[id.Value] = path;
                }

                plan = new JsonDocumentStore<ProjectState>(path, "a project's plan", StoreFailureMode.ReadOnly, health);
                _plans[id.Value] = plan;
                _openedAt[id.Value] = Stamp(path);
            }

            return plan;
        }
    }

    private static (DateTime Written, long Length)? Stamp(string path)
    {
        FileInfo file = new(path);

        return file.Exists ? (file.LastWriteTimeUtc, file.Length) : null;
    }
}
