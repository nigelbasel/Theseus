using System.Text.RegularExpressions;

namespace Theseus.Model.Duties;

/// <summary>
/// The <c>**Duty:**</c> lines a project file carries, one per live duty, under the workstreams table of the objective whose
/// table names the duty's card. They mirror duties.json for people and sessions reading the file: Theseus alone writes
/// them, rewriting every one on each change, and never reads a duty back from them.
/// </summary>
public static partial class ProjectDutyLines
{
    /// <summary>What every duty line begins with.</summary>
    public const string Prefix = "**Duty:**";

    /// <summary>One duty's line, such as "**Duty:** NDC bug triage · every 20 min · keep the queue running…".</summary>
    public static string Line(Duty duty, string cardTitle)
    {
        ArgumentNullException.ThrowIfNull(duty);

        string paused = duty.IsPaused ? " · paused" : string.Empty;

        return $"{Prefix} {cardTitle} · {duty.Name} · {duty.Cadence.Describe()}{paused} · {duty.FirstLine()}";
    }

    /// <summary>Whether a project's text has these duty lines, by objective, and no others.</summary>
    public static bool AreAs(string text, IReadOnlyDictionary<string, IReadOnlyList<string>> byObjective)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(byObjective);

        List<(string Objective, string Line)> found = [];
        string objective = string.Empty;

        foreach (string line in text.Split('\n').Select(line => line.TrimEnd()))
        {
            if (Heading().Match(line) is { Success: true } heading)
            {
                objective = heading.Groups[1].Value;
            }
            else if (line.StartsWith(Prefix, StringComparison.Ordinal))
            {
                found.Add((objective, line));
            }
        }

        return found.Count == byObjective.Sum(each => each.Value.Count)
               && byObjective.All(each => found.Where(line => line.Objective == each.Key).Select(line => line.Line).SequenceEqual(each.Value.Select(line => line.TrimEnd())));
    }

    [GeneratedRegex(@"^### Objective (\d+\.\d+): ")]
    private static partial Regex Heading();
}
