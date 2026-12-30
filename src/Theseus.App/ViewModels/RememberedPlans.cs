using Theseus.Model.Abstractions;
using Theseus.Model.Domain;

namespace Theseus.App.ViewModels;

/// <summary>
/// The plan files, telling the board of each plan written through them, so the board can be laid out from memory and never
/// shows what a plan said before the write.
/// </summary>
/// <param name="files">The plan files.</param>
/// <param name="written">Told each plan as written, on the thread that wrote it.</param>
public sealed class RememberedPlans(ISessionPlanFiles files, Action<string, SessionPlan> written) : ISessionPlanFiles
{
    /// <inheritdoc />
    public IReadOnlyList<string> Keys() => files.Keys();

    /// <inheritdoc />
    public string PathFor(string key) => files.PathFor(key);

    /// <inheritdoc />
    public SessionPlan? TryRead(string key) => files.TryRead(key);

    /// <inheritdoc />
    public void Write(string key, SessionPlan plan)
    {
        files.Write(key, plan);
        written(key, plan);
    }

    /// <inheritdoc />
    public bool TryAdd(string key, SessionPlan plan)
    {
        bool added = files.TryAdd(key, plan);

        if (added)
        {
            written(key, plan);
        }

        return added;
    }

    /// <inheritdoc />
    public void Update(string key, Func<SessionPlan, SessionPlan> change)
    {
        SessionPlan? changed = null;
        files.Update(key, plan => changed = change(plan));
        Tell(key, changed);
    }

    /// <inheritdoc />
    public Exception? UpdateOrKeep(string key, Func<SessionPlan, SessionPlan> change)
    {
        SessionPlan? changed = null;
        Exception? unwritten = files.UpdateOrKeep(key, plan => changed = change(plan));
        Tell(key, changed);

        return unwritten;
    }

    /// <inheritdoc />
    public void Delete(string key) => files.Delete(key);

    private void Tell(string key, SessionPlan? changed)
    {
        if (changed is not null)
        {
            written(key, changed);
        }
    }
}
