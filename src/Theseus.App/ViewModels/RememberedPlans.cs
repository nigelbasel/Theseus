using System.Collections.Concurrent;
using Theseus.Model.Abstractions;
using Theseus.Model.Domain;

namespace Theseus.App.ViewModels;

/// <summary>
/// The plan files, and what they said when last read with everything written since, so the board can be laid out from
/// memory and never shows what a plan said before a write. Used from any thread.
/// </summary>
/// <param name="files">The plan files.</param>
public sealed class RememberedPlans(ISessionPlanFiles files) : ISessionPlanFiles
{
    private readonly ConcurrentDictionary<string, Lock> _writing = new(StringComparer.OrdinalIgnoreCase);
    private readonly Lock _remembering = new();
    private readonly Dictionary<string, (long Number, SessionPlan? Plan)> _written = new(StringComparer.OrdinalIgnoreCase);
    private long _writes;
    private PlanReading? _last;

    /// <summary>The plans as last taken, with those written since; null before any reading is taken.</summary>
    public PlanReading? Last
    {
        get
        {
            lock (_remembering)
            {
                return _last is { } last ? WithWritesSince(last) : null;
            }
        }
    }

    /// <summary>Reads every plan file.</summary>
    public PlanReading Read()
    {
        long before;

        lock (_remembering)
        {
            before = _writes;
        }

        Dictionary<string, SessionPlan> plans = new(StringComparer.OrdinalIgnoreCase);
        int unreadable = 0;

        foreach (string key in files.Keys())
        {
            if (files.TryRead(key) is { } plan)
            {
                plans[key] = plan;
            }
            else
            {
                unreadable++;
            }
        }

        return new PlanReading(plans, unreadable) { WritesBefore = before };
    }

    /// <summary>Remembers a reading, and gives it with every plan written since it began.</summary>
    public PlanReading Take(PlanReading reading)
    {
        lock (_remembering)
        {
            _last = WithWritesSince(reading);

            return _last;
        }
    }

    /// <summary>Remembers the plan under <paramref name="key"/> as its file says now.</summary>
    public void Look(string key)
    {
        lock (WriterOf(key))
        {
            if (files.TryRead(key) is { } plan)
            {
                Remember(key, plan);
            }
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<string> Keys() => files.Keys();

    /// <inheritdoc />
    public string PathFor(string key) => files.PathFor(key);

    /// <inheritdoc />
    public SessionPlan? TryRead(string key) => files.TryRead(key);

    /// <inheritdoc />
    public void Write(string key, SessionPlan plan)
    {
        lock (WriterOf(key))
        {
            files.Write(key, plan);
            Remember(key, plan);
        }
    }

    /// <inheritdoc />
    public bool TryAdd(string key, SessionPlan plan)
    {
        lock (WriterOf(key))
        {
            bool added = files.TryAdd(key, plan);

            if (added)
            {
                Remember(key, plan);
            }

            return added;
        }
    }

    /// <inheritdoc />
    public void Update(string key, Func<SessionPlan, SessionPlan> change) => Change(key, change, noted =>
    {
        files.Update(key, noted);

        return null;
    });

    /// <inheritdoc />
    public Exception? UpdateOrKeep(string key, Func<SessionPlan, SessionPlan> change) => Change(key, change, noted => files.UpdateOrKeep(key, noted));

    /// <inheritdoc />
    public void Delete(string key)
    {
        lock (WriterOf(key))
        {
            files.Delete(key);
            Remember(key, null);
        }
    }

    private Exception? Change(string key, Func<SessionPlan, SessionPlan> change, Func<Func<SessionPlan, SessionPlan>, Exception?> write)
    {
        lock (WriterOf(key))
        {
            SessionPlan? changed = null;
            Exception? unwritten = write(plan => changed = change(plan));

            if (changed is not null)
            {
                Remember(key, changed);
            }

            return unwritten;
        }
    }

    // Held over the write and the remembering, so two writers of one plan are remembered in the order they wrote.
    private Lock WriterOf(string key) => _writing.GetOrAdd(key, _ => new Lock());

    private void Remember(string key, SessionPlan? plan)
    {
        lock (_remembering)
        {
            _written[key] = (++_writes, plan);
        }
    }

    private PlanReading WithWritesSince(PlanReading reading)
    {
        List<KeyValuePair<string, (long Number, SessionPlan? Plan)>> since = [.. _written.Where(write => write.Value.Number > reading.WritesBefore)];

        if (since.Count == 0)
        {
            return reading;
        }

        Dictionary<string, SessionPlan> plans = new(reading.Plans, StringComparer.OrdinalIgnoreCase);

        foreach ((string key, (long _, SessionPlan? plan)) in since)
        {
            if (plan is null)
            {
                plans.Remove(key);
            }
            else
            {
                plans[key] = plan;
            }
        }

        return reading with { Plans = plans, WritesBefore = _writes };
    }
}
