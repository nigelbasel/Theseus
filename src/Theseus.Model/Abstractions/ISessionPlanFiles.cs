using Theseus.Model.Domain;

namespace Theseus.Model.Abstractions;

/// <summary>
/// Reads and writes the plan files that Claude Code sessions themselves author. A plan that fails
/// validation is reported as absent rather than as a parse error, because the caller's correct
/// response is identical in both cases: keep the last known good version.
/// </summary>
public interface ISessionPlanFiles
{
    /// <summary>Every workstream key that has a plan file.</summary>
    IReadOnlyList<string> Keys();

    /// <summary>Where a workstream's plan file lives, whether or not it exists.</summary>
    string PathFor(string key);

    /// <summary>Reads a plan, returning null if it is missing, unreadable or incomplete.</summary>
    SessionPlan? TryRead(string key);

    /// <summary>Writes a plan atomically.</summary>
    void Write(string key, SessionPlan plan);

    /// <summary>
    /// Changes a plan that is there, as it is now; nothing when <paramref name="change"/> gives back the plan it was given.
    /// Use it, not a read and a write, so a change made meanwhile on another thread is kept.
    /// </summary>
    void Update(string key, Func<SessionPlan, SessionPlan> change)
    {
        if (TryRead(key) is { } plan && change(plan) is { } changed && !ReferenceEquals(changed, plan))
        {
            Write(key, changed);
        }
    }

    /// <summary>
    /// Changes a plan as <see cref="Update"/> does; when its file cannot be written, says why, and keeps the change in every
    /// plan read until it is written.
    /// </summary>
    Exception? UpdateOrKeep(string key, Func<SessionPlan, SessionPlan> change)
    {
        Update(key, change);

        return null;
    }

    /// <summary>Writes a plan under a key that has none, as one step; false, writing nothing, when the key is taken.</summary>
    bool TryAdd(string key, SessionPlan plan)
    {
        if (Keys().Contains(key, StringComparer.OrdinalIgnoreCase))
        {
            return false;
        }

        Write(key, plan);

        return true;
    }

    /// <summary>
    /// Writes a new plan under a key made from its title that no plan has, however many are being made at once; the key.
    /// </summary>
    string AddNew(SessionPlan plan, IEnumerable<string> alsoTaken)
    {
        ArgumentNullException.ThrowIfNull(plan);

        List<string> taken = [.. alsoTaken];
        string key = WorkstreamKey.Unique(plan.Title, [.. Keys(), .. taken]);

        while (!TryAdd(key, plan))
        {
            taken.Add(key);
            key = WorkstreamKey.Unique(plan.Title, [.. Keys(), .. taken]);
        }

        return key;
    }

    /// <summary>Removes a plan file for good. Silent when there was nothing there to remove.</summary>
    void Delete(string key);

    /// <summary>The number a new plan takes: one past the highest any plan holds, so a deleted plan's is never reused.</summary>
    int NextOrder() => Keys().Select(TryRead).OfType<SessionPlan>().Select(plan => plan.Order).DefaultIfEmpty(0).Max() + 1;
}
