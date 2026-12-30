using System.Text.Json.Nodes;
using Theseus.Model.Domain;
using Theseus.Model.Locks;
using Theseus.Model.Projects;

namespace Theseus.Model.Mcp;

/// <summary>
/// record_review and record_tests: how a coding step's Review and Tests cards record their half of a pass. Only those
/// cards may call them, each its own. Once both halves of a pass are in, the pass is written to the step's
/// <c>checks.jsonl</c> and <see cref="PassFinished"/> is told the building card.
/// </summary>
public sealed class CheckTools
{
    /// <summary>The reviewer's tool.</summary>
    public const string RecordReview = "record_review";

    /// <summary>The tester's tool.</summary>
    public const string RecordTests = "record_tests";

    private readonly Func<string, Workstream?> _cardOf;
    private readonly Func<string, CheckStepFacts?> _stepOf;
    private readonly Func<string, StepCheckRecords> _records;
    private readonly Func<DateTimeOffset> _clock;

    /// <summary>Creates the tools.</summary>
    /// <param name="cardOf">A card by its key, or null.</param>
    /// <param name="stepOf">A building card's step, by its key, or null when it is not a coding step in a project.</param>
    /// <param name="records">A step's check records, by its folder.</param>
    /// <param name="clock">The time now.</param>
    public CheckTools(Func<string, Workstream?> cardOf, Func<string, CheckStepFacts?> stepOf, Func<string, StepCheckRecords> records,
        Func<DateTimeOffset> clock)
    {
        _cardOf = cardOf;
        _stepOf = stepOf;
        _records = records;
        _clock = clock;
    }

    /// <summary>Whether a step's work is in the primary, so what is found in it must still hold there. Runs git. Unset, no step's is.</summary>
    public Func<CheckStepFacts, bool>? HasLanded { get; init; }

    /// <summary>What Theseus recorded a card running, by its key, which its result is held against. Unset, nothing was.</summary>
    public Func<string, IReadOnlyList<TestRun>>? RunsOf { get; init; }

    /// <summary>A file's text by its full path, or null when there is none, to find a test a note says was moved. Unset, no such note is accepted.</summary>
    public Func<string, string?> ReadFile { get; init; } = _ => null;

    /// <summary>The folder a building card's code is in, by its key, where a test a note says was moved is read. Unset, or null, only the step's own worktree is.</summary>
    public Func<string, string?> CodeOf { get; init; } = _ => null;

    /// <summary>The tools' names.</summary>
    public IReadOnlyList<string> Names { get; } = [RecordReview, RecordTests];

    /// <summary>Told the building card's key when a pass of its step has both halves in, on the thread that recorded it.</summary>
    public event Action<string>? PassFinished;

    /// <summary>Runs one of the tools for a session.</summary>
    public ProjectToolOutcome Call(string name, McpSession session, JsonObject arguments)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(arguments);

        WorkstreamRole wanted = name == RecordReview ? WorkstreamRole.Reviewer : WorkstreamRole.Tester;

        if (_cardOf(session.WorkstreamKey) is not { } card || card.Role != wanted || card.ChecksFor is not { } builder)
        {
            return ProjectToolOutcome.Refused($"Only a coding step's {(wanted == WorkstreamRole.Reviewer ? "Review" : "Tests")} card records this.");
        }

        if (_stepOf(builder) is not { } step)
        {
            return ProjectToolOutcome.Refused("The step this card checks is not a coding step in a project that reads, so there is nowhere to record it.");
        }

        if (step.Worktree.Length == 0 && CodeOf(builder) is { Length: > 0 } code)
        {
            step = step with { Worktree = code };
        }

        string commit = Text(arguments, "commit") ?? string.Empty;

        if (commit.Length == 0)
        {
            return ProjectToolOutcome.Refused("Give the commit you checked (git rev-parse HEAD).");
        }

        if (((name == RecordTests ? WhyBaseIsMissing(commit, arguments) : null) ?? WhyPrimaryIsMissing(name, step, arguments)) is { } missing)
        {
            return ProjectToolOutcome.Refused(missing);
        }

        StepCheckRecords records = _records(step.RecordsFolder);

        if (records.Read().ClosedBecause is { } closed)
        {
            return new ProjectToolOutcome($"Nothing was recorded: this step's review and tests were closed, since {closed}. Stop now.");
        }

        PassInProgress? current = records.Read().Current;
        int pass = current?.Pass ?? records.Read().NextPass;
        CheckPass? finished;

        if (name == RecordReview)
        {
            if (WhyTestNotesAreWrong(current?.ComparedTests?.Weakened ?? [], arguments, step.Worktree, ReadFile, out IReadOnlyList<AcceptedTestNote> accepted) is { } wrong)
            {
                return ProjectToolOutcome.Refused(wrong);
            }

            finished = records.Review(Review(card.Key, commit, pass, arguments) with
            {
                IsRechecked = IsRechecked(step, arguments),
                AcceptedTestNotes = accepted,
            });
        }
        else
        {
            DateTimeOffset? passBefore = records.Read().Passes.LastOrDefault()?.Tests.AtUtc;
            TestsClaim claim = new(Tests(card.Key, commit, arguments) with { IsRechecked = IsRechecked(step, arguments) },
                new RecordedRuns(RunsOf?.Invoke(card.Key) ?? [], passBefore));

            if (claim.Disagreement is { } disagreement)
            {
                return ProjectToolOutcome.Refused(disagreement);
            }

            finished = records.Tests(claim.Kept);
        }

        if (finished is null)
        {
            return new ProjectToolOutcome($"Recorded your half of pass {pass}. Nothing more is needed: stop now.");
        }

        PassFinished?.Invoke(builder);

        return new ProjectToolOutcome($"Recorded. Pass {pass} is complete, and {step.Title} is told the result. Stop now.");
    }

    private ReviewHalf Review(string card, string commit, int pass, JsonObject arguments)
    {
        List<CheckFinding> findings = [];

        foreach (JsonObject finding in (arguments["findings"] as JsonArray ?? []).OfType<JsonObject>())
        {
            string text = Text(finding, "text") ?? string.Empty;

            if (text.Length > 0)
            {
                FindingKind kind = Enum.TryParse(Text(finding, "kind"), ignoreCase: true, out FindingKind parsed) ? parsed : FindingKind.Other;
                findings.Add(new CheckFinding($"{pass}.{findings.Count + 1}", kind, text));
            }
        }

        return new ReviewHalf(card, commit, findings, Strings(arguments["fixed"]), Text(arguments, "comments") ?? string.Empty, _clock())
        {
            PrimaryCommit = Text(arguments, "primary_commit") ?? string.Empty,
            FixedSince = FixedSince(arguments),
        };
    }

    private static string? WhyTestNotesAreWrong(IReadOnlyList<CheckFinding> weakened, JsonObject arguments, string worktree,
        Func<string, string?> read, out IReadOnlyList<AcceptedTestNote> accepted)
    {
        accepted = [];

        if ((arguments["findings"] as JsonArray ?? []).OfType<JsonObject>().Any(finding =>
                string.Equals(Text(finding, "kind"), nameof(FindingKind.TestWeakened), StringComparison.OrdinalIgnoreCase)))
        {
            return "Only Theseus records a weakened test, from its own comparison. Those it found are findings already; for another, use the kind DisabledTest or Tests.";
        }

        List<AcceptedTestNote> notes = [];

        foreach ((string id, string why, string movedTo, string testNow) in TestNotes(arguments))
        {
            if (weakened.FirstOrDefault(finding => finding.Id == id) is not { } finding)
            {
                return $"accepted_test_notes names {(id.Length == 0 ? "no id" : id)}, which is no weakened test of this pass. Use the ids in the file your brief names.";
            }

            if (why.Length == 0)
            {
                return "Say in accepted_test_notes why each note is right: what the test expected, and why that was wrong, or, for a test moved, that you read "
                    + "both and it asserts the same.";
            }

            if (movedTo.Length > 0 || testNow.Length > 0)
            {
                if (new MovedTest(movedTo, testNow).WhyNotThere(finding, worktree, read) is { } notThere)
                {
                    return notThere;
                }

                notes.Add(new AcceptedTestNote(finding.Text, why) { MovedTo = $"{movedTo}, {testNow}" });
                continue;
            }

            notes.Add(new AcceptedTestNote(finding.Text, why));
        }

        accepted = notes;

        return null;
    }

    private static List<(string Id, string Why, string MovedTo, string TestNow)> TestNotes(JsonObject arguments) =>
    [
        .. (arguments["accepted_test_notes"] as JsonArray ?? []).OfType<JsonObject>()
            .Select(note => (Text(note, "id") ?? string.Empty, Text(note, "why") ?? string.Empty, Text(note, "moved_to") ?? string.Empty,
                Text(note, "test_now") ?? string.Empty)),
    ];

    private static List<ScenarioVerdict> Scenarios(JsonObject arguments)
    {
        List<ScenarioVerdict> scenarios = [];

        foreach (JsonObject scenario in (arguments["scenarios"] as JsonArray ?? []).OfType<JsonObject>())
        {
            if (Text(scenario, "name") is { Length: > 0 } scenarioName)
            {
                bool passed = scenario["passed"] is JsonValue value && value.TryGetValue(out bool flag) && flag;
                scenarios.Add(new ScenarioVerdict(scenarioName, passed, FirstLine(Text(scenario, "reason") ?? string.Empty)));
            }
        }

        return scenarios;
    }

    private TestsHalf Tests(string card, string commit, JsonObject arguments)
    {
        List<BaseFailure> onBase = FailingOnBase(arguments);
        List<FixedSince> fixedSince = FixedSince(arguments);

        return new TestsHalf(card, commit, Number(arguments, "run"), Number(arguments, "failed") - onBase.Count - fixedSince.Count,
            Failures(arguments), Scenarios(arguments), _clock())
        {
            BaseCommit = Text(arguments, "base_commit") ?? string.Empty,
            FailingOnBase = onBase,
            PrimaryCommit = Text(arguments, "primary_commit") ?? string.Empty,
            FixedSince = fixedSince,
        };
    }

    private static string Failures(JsonObject arguments)
    {
        string?[] lines =
        [
            Text(arguments, "failures"),
            Text(arguments, "base_not_run") is { Length: > 0 } onBase ? $"Not run on the base commit: {onBase}" : null,
            Text(arguments, "primary_not_run") is { Length: > 0 } onPrimary ? $"Not run on the primary as it now stands: {onPrimary}" : null,
        ];

        return string.Join(Environment.NewLine, lines.Where(line => !string.IsNullOrEmpty(line)));
    }

    private static string? WhyBaseIsMissing(string commit, JsonObject arguments)
    {
        int failed = Number(arguments, "failed");
        string baseCommit = Text(arguments, "base_commit") ?? string.Empty;

        List<BaseFailure> onBase = FailingOnBase(arguments);

        if (onBase.Any(failure => failure.Test.Length == 0) || onBase.DistinctBy(failure => failure.Test).Count() < onBase.Count)
        {
            return "Give each test in failing_on_base once, by its full name, with its case when it has cases.";
        }

        List<FixedSince> fixedSince = FixedSince(arguments);

        if (onBase.Any(failure => fixedSince.Any(each => each.What == failure.Test)))
        {
            return "Give each failing test in failing_on_base or in fixed_since, not in both.";
        }

        if (onBase.Count + fixedSince.Count > failed)
        {
            return "More tests fail on the base commit, or are fixed since, than failed: failed counts every failing test, those among them.";
        }

        if (failed > 0 && onBase.Count + fixedSince.Count == failed && Text(arguments, "failures") is { Length: > 0 })
        {
            return "failures is only for tests that count against the step, and none is left once failing_on_base and fixed_since are taken from failed. Leave the tests "
                   + "in those two out of failures, and leave it empty when no other failed. If another did fail, count it in failed. Put only failing tests in fixed_since: a hidden scenario that passes on the primary is recorded as passed, with that commit in its reason.";
        }

        if (failed == 0 || (onBase.Count == 0 && Text(arguments, "base_not_run") is { Length: > 0 }))
        {
            return null;
        }

        if (baseCommit.Length == 0)
        {
            return "Run each failing test on the step's base commit first, as your brief says, and give base_commit and failing_on_base. "
                   + "If it cannot be built or run there, say why in base_not_run.";
        }

        return commit.StartsWith(baseCommit, StringComparison.OrdinalIgnoreCase) || baseCommit.StartsWith(commit, StringComparison.OrdinalIgnoreCase)
            ? "The base commit is the commit you tested, so it has the step's change. Use the commit before the step's first."
            : null;
    }

    private string? WhyPrimaryIsMissing(string tool, CheckStepFacts step, JsonObject arguments)
    {
        List<FixedSince> fixedSince = FixedSince(arguments);

        if (fixedSince.Any(each => each.What.Length == 0 || each.Commit.Length == 0) || fixedSince.DistinctBy(each => each.What).Count() < fixedSince.Count)
        {
            return "Give each of fixed_since once, with what was found and the commit that fixed it.";
        }

        if (Scenarios(arguments).Any(scenario => fixedSince.Any(each => each.What.Equals(scenario.Name, StringComparison.OrdinalIgnoreCase))))
        {
            return "Put only failing tests in fixed_since: a hidden scenario that passes on the primary is recorded as passed, with that commit in its reason.";
        }

        if (Text(arguments, "primary_commit") is { Length: > 0 })
        {
            return Text(arguments, "primary_not_run") is { Length: > 0 }
                ? "Give primary_commit when what failed was run again on the primary, or primary_not_run when it could not be, not both."
                : null;
        }

        if (fixedSince.Count > 0)
        {
            return "Give the commit of the primary you found these fixed on in primary_commit.";
        }

        bool isExcused = step.BaseBranch.Length == 0 || (tool == RecordTests && Text(arguments, "primary_not_run") is { Length: > 0 });

        if (isExcused || (FailingOnBase(arguments).Count == 0 && !(FoundSomething(arguments) && HasLanded?.Invoke(step) == true)))
        {
            return null;
        }

        return tool == RecordTests
            ? $"Run each failing test and hidden scenario again on origin/{step.BaseBranch} as it now stands first, and give its commit in primary_commit. A test "
              + "that passes there goes in fixed_since, with the commit that fixed it, and nowhere else; a scenario that passes there is recorded as passed, with "
              + "that commit in its reason. If it cannot be built or run there, say why in primary_not_run."
            : $"Check each finding again on origin/{step.BaseBranch} as it now stands first, and give its commit in primary_commit. A finding that no longer holds "
              + "there goes in fixed_since, with the commit that fixed it, and nowhere else.";
    }

    private bool IsRechecked(CheckStepFacts step, JsonObject arguments) =>
        Text(arguments, "primary_commit") is { Length: > 0 } && HasLanded?.Invoke(step) == true;

    private static bool FoundSomething(JsonObject arguments) => (arguments["findings"] as JsonArray)?.Count > 0 || Number(arguments, "failed") > 0
        || Scenarios(arguments).Any(scenario => !scenario.Passed);

    private static List<FixedSince> FixedSince(JsonObject arguments) =>
    [
        .. (arguments["fixed_since"] as JsonArray ?? []).OfType<JsonObject>()
            .Select(each => new FixedSince(Text(each, "what") ?? string.Empty, Text(each, "commit") ?? string.Empty)),
    ];

    private static List<BaseFailure> FailingOnBase(JsonObject arguments) =>
    [
        .. (arguments["failing_on_base"] as JsonArray ?? []).OfType<JsonObject>()
            .Select(failure => new BaseFailure(Text(failure, "test") ?? string.Empty, FirstLine(Text(failure, "error") ?? string.Empty))),
    ];

    private static string? Text(JsonObject arguments, string name) =>
        arguments[name] is JsonValue value && value.TryGetValue(out string? text) ? text.Trim() : null;

    private static int Number(JsonObject arguments, string name) => arguments[name] switch
    {
        JsonValue value when value.TryGetValue(out int number) => Math.Max(0, number),
        JsonValue value when value.TryGetValue(out string? text) && int.TryParse(text, out int parsed) => Math.Max(0, parsed),
        _ => 0,
    };

    private static List<string> Strings(JsonNode? node) =>
        [.. (node as JsonArray ?? []).OfType<JsonValue>().Select(value => value.TryGetValue(out string? text) ? text.Trim() : null).OfType<string>()];

    private static string FirstLine(string text) => text.Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim() ?? string.Empty;
}
