using System.Globalization;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Theseus.Model.Locks;

/// <summary>A command run through the lock script, as Theseus recorded it, whether or not it took a lock.</summary>
/// <param name="Id">Tells its start and its end as one run.</param>
/// <param name="Card">The card that ran it, or null when no card did.</param>
/// <param name="Label">What the session called it.</param>
/// <param name="Commit">The commit checked out when it started, or null outside a repository.</param>
/// <param name="HasUncommittedChanges">Whether files differed from that commit, so the run says nothing about the commit.</param>
/// <param name="Command">The command, or for a hidden scenario only its name.</param>
/// <param name="CommandKey">The same for every run of one command in one folder, even when the command is not kept.</param>
public sealed record TestRun(
    string Id,
    string? Card,
    string Label,
    string? Commit,
    bool HasUncommittedChanges,
    string? Command,
    string CommandKey,
    DateTimeOffset StartedUtc)
{
    // Only what is surely a build alone. A chain, a build target, and a compose command that also runs may all run tests, and
    // taking one of those for a build would let any count be reported.
    private static readonly Regex BuildCommand = new(
        @"^\s*(dotnet(\.exe)?\s+(build|restore|clean)|nuget(\.exe)?\s+restore"
        + @"|docker(\s+buildx)?\s+build|docker(-compose|\s+compose)(\s+(-[fp]|--[\w-]+)(=|\s+)[^\s;&|]+)*\s+build"
        + @"|(npm|pnpm|yarn)\s+(ci|install|(run\s+)?build))(?=\s|$)(?![^;&|]*\s(--?|/)(t:|target[:=\s]))[^;&|\n]*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>The hidden scenario it ran, or null.</summary>
    public string? Scenario { get; init; }

    /// <summary>When it ended, or null while it runs and for ever when it died.</summary>
    public DateTimeOffset? EndedUtc { get; init; }

    public int? ExitCode { get; init; }

    /// <summary>The run it stands in the place of, whose command was at fault, or null.</summary>
    public string? Replaces { get; init; }

    /// <summary>The names of the result files its counts were read from. One the lock script had made is gone once read.</summary>
    public IReadOnlyList<string> ResultFiles { get; init; } = [];

    /// <summary>What each test assembly did; null when there was no result file to read.</summary>
    public IReadOnlyList<SuiteResult>? Suites { get; init; }

    /// <summary>The run without which tests ran, which only a report still to come is held against.</summary>
    [JsonIgnore]
    public TestRun WithoutTests => this with { Suites = Suites is null ? null : [.. Suites.Select(suite => suite.WithoutTests)] };

    /// <summary>How many tests ran, by its result files.</summary>
    [JsonIgnore]
    public int Executed => Suites?.Sum(suite => suite.Executed) ?? 0;

    /// <summary>How many tests failed, by its result files.</summary>
    [JsonIgnore]
    public int Failed => Suites?.Sum(suite => suite.Failed) ?? 0;

    /// <summary>Whether it ended well: a run whose result file says no test ran proves nothing, whatever its exit code.</summary>
    [JsonIgnore]
    public bool Passed => ExitCode == 0 && (Suites is null || (Executed > 0 && Failed == 0));

    /// <summary>Whether it was cut off, or ended with an error that no failing test explains.</summary>
    [JsonIgnore]
    public bool BrokeOff => ExitCode is null || (ExitCode != 0 && Failed == 0);

    /// <summary>Whether its command only builds or restores, so that it has no tests to count.</summary>
    [JsonIgnore]
    public bool OnlyBuilds => Suites is null && Command is not null && BuildCommand.IsMatch(Command);

    /// <summary>What was recorded, in a few words, such as "4,612 run, 0 failed, exit 0".</summary>
    [JsonIgnore]
    public string Figures => ExitCode is not { } exit ? "not finished"
        : Suites is null ? string.Create(CultureInfo.InvariantCulture, $"exit {exit}, with no result file to count tests from")
        : string.Create(CultureInfo.InvariantCulture, $"{Executed:N0} run, {Failed:N0} failed, exit {exit}");

    /// <summary>Whether it ran on a commit, given in full or shortened.</summary>
    public bool IsOn(string commit) =>
        !string.IsNullOrEmpty(commit) && !string.IsNullOrEmpty(Commit)
        && (Commit.StartsWith(commit, StringComparison.OrdinalIgnoreCase) || commit.StartsWith(Commit, StringComparison.OrdinalIgnoreCase));
}
