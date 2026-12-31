using System.Collections.Concurrent;
using System.Text.Json;
using Theseus.Model.Abstractions;
using Theseus.Model.Diagnostics;
using Theseus.Model.Domain;

namespace Theseus.Model.Persistence;

/// <inheritdoc />
public sealed class PlanStore : ISessionPlanFiles
{
    private readonly string _directory;
    private readonly Dictionary<string, SessionPlan> _lastGood = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _rejected = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Func<SessionPlan, SessionPlan>> _kept = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _retrying = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, Lock> _writing = new(StringComparer.OrdinalIgnoreCase);
    private readonly Lock _gate = new();

    /// <summary>Creates a store over a directory of plan files.</summary>
    /// <param name="directory">The directory holding <c>&lt;key&gt;.json</c> files.</param>
    public PlanStore(string directory) => _directory = directory;

    /// <inheritdoc />
    public IReadOnlyList<string> Keys()
    {
        if (!Directory.Exists(_directory))
        {
            return [];
        }

        return Directory.EnumerateFiles(_directory, "*.json")
            .Select(Path.GetFileNameWithoutExtension)
            .Where(key => !string.IsNullOrEmpty(key))
            .Select(key => key!)
            .OrderBy(key => key, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <inheritdoc />
    public string PathFor(string key) => Path.Combine(_directory, $"{key}.json");

    /// <summary>
    /// Reads a plan once. A plan caught half-written by its session, or otherwise unusable while its file is there, reads
    /// as the last good plan read from it, so the next pass reads it again rather than this one waiting; a plan whose file
    /// has gone reads as absent. A change kept by <see cref="UpdateOrKeep"/> is in the plan read, and is tried again.
    /// </summary>
    public SessionPlan? TryRead(string key)
    {
        string path = PathFor(key);
        string? text = AtomicFile.TryReadAllText(path);

        if (text is null && !File.Exists(path))
        {
            lock (_gate)
            {
                _lastGood.Remove(key);
                _rejected.Remove(key);
                _kept.Remove(key);
            }

            return null;
        }

        if (text is not null && !WasRejected(key, text) && Parsed(key, text) is { } plan)
        {
            lock (_gate)
            {
                _lastGood[key] = plan;
            }

            return WithKept(key, plan);
        }

        SessionPlan? lastGood;

        lock (_gate)
        {
            lastGood = _lastGood.GetValueOrDefault(key);
        }

        return lastGood is null ? null : WithKept(key, lastGood);
    }

    /// <inheritdoc />
    public void Write(string key, SessionPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);

        lock (WritingTo(key))
        {
            try
            {
                Save(key, plan);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                TheseusLog.Warning(exception, "Plan {Key} could not be saved", key);

                throw;
            }
        }
    }

    /// <inheritdoc />
    public bool TryAdd(string key, SessionPlan plan)
    {
        lock (WritingTo(key))
        {
            if (Keys().Contains(key, StringComparer.OrdinalIgnoreCase))
            {
                return false;
            }

            Write(key, plan);

            return true;
        }
    }

    /// <inheritdoc />
    public void Update(string key, Func<SessionPlan, SessionPlan> change)
    {
        ArgumentNullException.ThrowIfNull(change);

        lock (WritingTo(key))
        {
            if (TryRead(key) is { } plan && change(plan) is { } changed && !ReferenceEquals(changed, plan))
            {
                Write(key, changed);
            }
        }
    }

    /// <inheritdoc />
    public Exception? UpdateOrKeep(string key, Func<SessionPlan, SessionPlan> change)
    {
        lock (WritingTo(key))
        {
            try
            {
                Update(key, change);

                return null;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                lock (_gate)
                {
                    _kept[key] = _kept.TryGetValue(key, out Func<SessionPlan, SessionPlan>? earlier) ? plan => change(earlier(plan)) : change;
                }

                TheseusLog.Warning(exception, "Plan {Key} could not be written; the change is kept and tried again", key);

                return exception;
            }
        }
    }

    /// <inheritdoc />
    public void Delete(string key)
    {
        try
        {
            File.Delete(PathFor(key));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            TheseusLog.Warning(exception, "Plan {Key} could not be deleted", key);
        }
    }

    private SessionPlan WithKept(string key, SessionPlan plan)
    {
        Func<SessionPlan, SessionPlan>? kept;
        bool retry;

        lock (_gate)
        {
            retry = _kept.TryGetValue(key, out kept) && _retrying.Add(key);
        }

        if (retry)
        {
            // Waiting for a locked file takes seconds, and the window's thread reads plans.
            _ = Task.Run(() => WriteKept(key));
        }

        return kept is null ? plan : kept(plan);
    }

    private void WriteKept(string key)
    {
        try
        {
            lock (WritingTo(key))
            {
                if (IsKept(key) && TryRead(key) is { } plan)
                {
                    Save(key, plan);
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The first failure was logged; each later read tries again.
        }
        finally
        {
            lock (_gate)
            {
                _retrying.Remove(key);
            }
        }
    }

    private bool IsKept(string key)
    {
        lock (_gate)
        {
            return _kept.ContainsKey(key);
        }
    }

    private void Save(string key, SessionPlan plan)
    {
        AtomicFile.WriteAllText(PathFor(key), JsonSerializer.Serialize(plan, TheseusJson.Readable));

        lock (_gate)
        {
            _kept.Remove(key);
        }
    }

    private Lock WritingTo(string key) => _writing.GetOrAdd(key, _ => new Lock());

    private static bool IsUsable(SessionPlan plan) =>
        !string.IsNullOrWhiteSpace(plan.Prompt)
        && !string.IsNullOrWhiteSpace(plan.Cwd)
        && !string.IsNullOrWhiteSpace(plan.WrittenAt);

    // A plan read every refresh that cannot be used is said once; the same text is not parsed again until it changes.
    private bool WasRejected(string key, string text)
    {
        lock (_gate)
        {
            return _rejected.TryGetValue(key, out string? rejected) && string.Equals(rejected, text, StringComparison.Ordinal);
        }
    }

    private void Reject(string key, string text)
    {
        lock (_gate)
        {
            _rejected[key] = text;
        }
    }

    private SessionPlan? Parsed(string key, string text)
    {
        SessionPlan? plan;

        try
        {
            plan = JsonSerializer.Deserialize<SessionPlan>(text, TheseusJson.Readable);
        }
        catch (JsonException exception)
        {
            TheseusLog.Warning("Plan {Key} did not parse: {Reason}", key, exception.Message);
            Reject(key, text);

            return null;
        }

        if (plan is not null && !IsUsable(plan))
        {
            TheseusLog.Warning("Plan {Key} is missing a prompt, working directory or timestamp, so it is being ignored", key);
            Reject(key, text);

            return null;
        }

        lock (_gate)
        {
            _rejected.Remove(key);
        }

        return plan;
    }
}
