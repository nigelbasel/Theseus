namespace Theseus.Model.Diagnostics;

/// <summary>
/// What the splash screen says while Theseus starts: the step it is on, how far through that is, and, once the step has
/// run well past its usual time, that it has. Written by the start-up's thread and read by the splash screen's.
/// </summary>
public sealed class StartupProgress
{
    private const double TimesUsual = 1.5;

    private static readonly TimeSpan Grace = TimeSpan.FromSeconds(2);

    private readonly TimeProvider _clock;
    private readonly IReadOnlyList<string> _steps;
    private readonly Dictionary<string, TimeSpan> _took = new(StringComparer.Ordinal);
    private volatile IReadOnlyDictionary<string, TimeSpan> _usual = new Dictionary<string, TimeSpan>();
    private volatile Step _step;

    /// <summary>Starts timing a start-up that takes these steps, in this order.</summary>
    public StartupProgress(TimeProvider clock, IReadOnlyList<string> steps)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(steps);

        _clock = clock;
        _steps = steps;
        StartedUtc = clock.GetUtcNow();
        _step = new Step("Starting…", StartedUtc, 0);
    }

    public DateTimeOffset StartedUtc { get; }

    /// <summary>What start-up is doing now, as the owner reads it.</summary>
    public string Line => _step.Doing;

    /// <summary>How far through start-up is, such as "Step 2 of 4"; empty before its first step.</summary>
    public string Place => _step is { Place: > 0 and int place } ? $"Step {place} of {_steps.Count}" : string.Empty;

    /// <summary>That the current step is taking longer than usual, or empty when it is not or its usual time is not known.</summary>
    public string Waiting
    {
        get
        {
            Step step = _step;
            TimeSpan so = _clock.GetUtcNow() - step.Since;

            return _usual.TryGetValue(step.Doing, out TimeSpan usual) && so > usual * TimesUsual + Grace
                ? $"{step.Doing.TrimEnd('…')} is taking longer than usual: {Seconds(so)} so far, usually {Seconds(usual)}."
                : string.Empty;
        }
    }

    public IReadOnlyDictionary<string, TimeSpan> Usual
    {
        set => _usual = value;
    }

    /// <summary>Says what start-up does next.</summary>
    public void Doing(string what)
    {
        Step ended = _step;
        DateTimeOffset now = _clock.GetUtcNow();

        if (ended.Place > 0)
        {
            _took[ended.Doing] = now - ended.Since;
        }

        int index = _steps.Index().FirstOrDefault(each => each.Item == what, (Index: -1, Item: what)).Index;
        _step = new Step(what, now, index >= 0 ? index + 1 : ended.Place);
    }

    /// <summary>Ends the last step, and gives how long each took.</summary>
    public StartupTimes End()
    {
        Doing(Line);

        return new StartupTimes(StartedUtc, _took.Where(step => _steps.Contains(step.Key)).ToDictionary());
    }

    private static string Seconds(TimeSpan span) => $"{Math.Max(1, (int)span.TotalSeconds)} s";

    private sealed record Step(string Doing, DateTimeOffset Since, int Place);
}
