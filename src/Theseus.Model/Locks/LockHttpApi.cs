using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Theseus.Model.Primitives;

namespace Theseus.Model.Locks;

/// <summary>
/// The lock book over plain HTTP, for the wrapper script and the guard hook, which cannot call MCP tools
/// . Every call is a POST of one JSON object to <c>/locks/&lt;verb&gt;</c>, and a GET of
/// <c>/locks/</c> lists what is held and waiting.
///
/// A token is only ever returned to the request that created it, never in a listing, so only the
/// requester can attach or release. Reordering, cancelling and releasing someone else's lock are not
/// offered here at all: they belong to the board.
/// </summary>
public sealed class LockHttpApi
{
    private readonly LockBook _book;
    private readonly Func<DateTimeOffset> _clock;
    private readonly TestRunRecorder? _runs;

    /// <summary>Creates the API over a lock book.</summary>
    /// <param name="runs">Records what runs through the script; without it nothing is recorded.</param>
    public LockHttpApi(LockBook book, Func<DateTimeOffset> clock, TestRunRecorder? runs = null)
    {
        _runs = runs;
        _book = book;
        _clock = clock;
    }

    /// <summary>Answers one request. <paramref name="verb"/> is the path after <c>/locks/</c>.</summary>
    public McpResponse Handle(string method, string verb, string body)
    {
        if (string.Equals(method, "GET", StringComparison.OrdinalIgnoreCase) && verb.Length == 0)
        {
            return Json(200, Listing());
        }

        if (!string.Equals(method, "POST", StringComparison.OrdinalIgnoreCase))
        {
            return Json(405, Problem("Use POST, or GET /locks/ for the listing."));
        }

        JsonObject request;

        try
        {
            request = JsonNode.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body) as JsonObject ?? [];
        }
        catch (JsonException)
        {
            return Json(400, Problem("The body is not a JSON object."));
        }

        return verb switch
        {
            "request" => Requested(Asked(request)),
            "queue" => Requested(Asked(request) with { Mode = HoldMode.Process, Told = true }),
            "leave" => Answer(_book.Leave(Asked(request) with { Mode = HoldMode.Process })),
            "finish" => request["exit"] is JsonValue exit && exit.TryGetValue<int>(out int exitCode)
                ? Finish(request, exitCode)
                : Json(400, Problem("finish needs the command's exit code as exit.")),
            "check" => WithToken(request, _book.Check),
            "release" => WithToken(request, _book.Release),
            "attach" => request["pid"] is JsonValue pid && pid.TryGetValue<int>(out int processId)
                ? WithToken(request, token => Attach(token, processId, request))
                : Json(400, Problem("attach needs the Windows process id as pid.")),
            _ => Json(404, Problem($"Unknown lock call '{verb}'. Use request, queue, check, attach, finish, release or leave.")),
        };
    }

    private McpResponse Requested(LockRequest request) =>
        request.Scenario is not null && _runs?.MayRunScenarios(request.Card) != true
            ? Answer(new LockAnswer(LockStatus.Refused, "Only a Tests or verifier card runs hidden scenarios."))
            : Answer(_book.Request(request));

    private LockAnswer Attach(string token, int processId, JsonObject request)
    {
        if (TicketOf(token) is { } waiting && !string.Equals(waiting.Scenario, Text(request, "scenario"), StringComparison.Ordinal))
        {
            return new LockAnswer(LockStatus.Refused, "Give --scenario the same name here as when the run was asked for, or leave it out of both.", token);
        }

        string? replaces = Text(request, "replaces");

        if (replaces is not null && TicketOf(token) is { } replacing && _runs?.CannotReplace(replacing, replaces) is { } why)
        {
            return new LockAnswer(LockStatus.Refused, why, token);
        }

        LockAnswer answer = _book.Attach(token, processId);

        if (answer.Status == LockStatus.Granted && TicketOf(token) is { } ticket)
        {
            _runs?.Started(ticket, new RunStart(Text(request, "command"), Text(request, "commit"), Flag(request, "dirty"), replaces));
        }

        return answer;
    }

    private McpResponse Finish(JsonObject request, int exitCode)
    {
        if (Text(request, "token") is not { } token)
        {
            return WithToken(request, _book.Check);
        }

        LockTicket? ticket = TicketOf(token);
        LockAnswer answer = _book.Finish(token, exitCode);
        string[] files = (Text(request, "results") ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        TestRun? run = ticket is { IsHolder: true } ? _runs?.Ended(ticket, exitCode, files) : null;

        return Answer(answer, run);
    }

    private LockTicket? TicketOf(string token) => _book.Snapshot().FirstOrDefault(ticket => string.Equals(ticket.Token, token, StringComparison.Ordinal));

    private static bool Flag(JsonObject request, string name) =>
        request[name] is JsonValue value && (value.TryGetValue(out bool flag) ? flag : string.Equals(Text(request, name), "true", StringComparison.OrdinalIgnoreCase));

    private static LockRequest Asked(JsonObject request) => new(
        Text(request, "lock") ?? string.Empty,
        Text(request, "who") ?? string.Empty,
        Text(request, "purpose") ?? string.Empty,
        string.Equals(Text(request, "mode"), "session", StringComparison.OrdinalIgnoreCase) ? HoldMode.Session : HoldMode.Process,
        Text(request, "cwd"),
        Text(request, "sessionId"),
        Text(request, "reason"),
        Scope: ScopeText.Parse(request["scope"]),
        Owner: Text(request, "owner"),
        Card: Text(request, "card"),
        Command: Text(request, "command"),
        Commit: Text(request, "commit"),
        Again: Flag(request, "again"),
        Root: Text(request, "root"),
        Since: DateTimeOffset.TryParse(Text(request, "since"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset since) ? since : null,
        NoLock: Flag(request, "noLock"),
        Scenario: Text(request, "scenario"));

    private McpResponse WithToken(JsonObject request, Func<string, LockAnswer> call) =>
        Text(request, "token") is { } token
            ? Answer(call(token))
            : Json(400, Problem("This call needs the token the request returned."));

    private McpResponse Answer(LockAnswer answer, TestRun? recorded = null)
    {
        JsonObject json = new JsonObject
        {
            ["status"] = answer.Status.ToString().ToLowerInvariant(),
            ["detail"] = answer.Detail,
            ["token"] = answer.Token,
            ["lock"] = answer.Lock,
            ["position"] = answer.Position,
            ["reservedUntil"] = answer.ReservedUntilUtc?.ToString("o", CultureInfo.InvariantCulture),
            ["holder"] = answer.Holder is { } holder ? Public(holder) : null,
            ["scope"] = answer.Scope is { } scope ? Names(scope) : null,
            ["recorded"] = recorded?.Figures,
            ["run"] = recorded?.Id,
        };

        return Json(answer.Status == LockStatus.Refused ? 400 : 200, json);
    }

    /// <summary>
    /// Everything held and waiting. <c>locks</c> keeps the shape from before scopes, a row per predefined scope with
    /// the first hold and every waiter that clashes with it, so older clients still read it.
    /// </summary>
    private JsonObject Listing()
    {
        IReadOnlyList<LockTicket> tickets = _book.Snapshot();
        ResourceTable table = _book.Table;

        return new JsonObject
        {
            ["now"] = _clock().ToString("o", CultureInfo.InvariantCulture),
            ["locks"] = new JsonArray([.. LockNames.All.Select(name =>
            {
                IReadOnlyList<ResourceClaim> scope = PredefinedScopes.Find(name, table)!;
                List<LockTicket> clashing = tickets.Where(ticket => !table.Fits(scope, [ticket.Claims])).ToList();

                return (JsonNode?)new JsonObject
                {
                    ["name"] = name,
                    ["guards"] = LockNames.Describe(name),
                    ["holder"] = clashing.FirstOrDefault(ticket => ticket.IsHolder) is { } holder ? Public(holder.PublicView()) : null,
                    ["waiting"] = new JsonArray([.. clashing.Where(ticket => !ticket.IsHolder).Select(ticket => (JsonNode?)Public(ticket.PublicView()))]),
                };
            })]),
            ["tickets"] = new JsonArray([.. tickets.Select(ticket => (JsonNode?)Public(ticket.PublicView()))]),
            ["memory"] = _book.MemoryNow()?.Text,
            ["memoryHold"] = _book.MemoryHeldBack()?.Text,
            ["resources"] = new JsonArray([.. ResourceNames(tickets, table).Select(name => (JsonNode?)new JsonObject
            {
                ["name"] = name,
                ["capacity"] = table.Capacity(name),
                ["known"] = table.IsKnown(name),
                ["holders"] = Using(tickets.Where(ticket => ticket.IsHolder), name),
                ["waiting"] = Using(tickets.Where(ticket => !ticket.IsHolder), name),
            })]),
            ["deadlocks"] = new JsonArray([.. _book.StoppedDeadlocks().Reverse().Select(stopped => (JsonNode?)new JsonObject
            {
                ["when"] = stopped.WhenUtc.ToString("o", CultureInfo.InvariantCulture),
                ["owners"] = new JsonArray([.. stopped.Owners.Select(owner => (JsonNode?)owner)]),
                ["resources"] = new JsonArray([.. stopped.Resources.Select(resource => (JsonNode?)resource)]),
                ["detail"] = stopped.Detail,
            })]),
            ["runs"] = new JsonArray([.. _book.RecentRuns().Reverse().Select(run => (JsonNode?)new JsonObject
            {
                ["card"] = run.Card,
                ["commit"] = run.Commit,
                ["command"] = run.Command,
                ["exit"] = run.ExitCode,
                ["when"] = run.WhenUtc.ToString("o", CultureInfo.InvariantCulture),
                ["purpose"] = run.Purpose,
                ["peak"] = run.PeakBytes is { } peak ? new MemorySize(peak).ToString() : null,
            })]),
            ["rules"] = new JsonArray([.. table.Rules.Select(rule => (JsonNode?)new JsonObject
            {
                ["name"] = rule.Name,
                ["capacity"] = rule.Capacity,
                ["clashesWith"] = new JsonArray([.. rule.ClashesWith.Select(other => (JsonNode?)other)]),
                ["why"] = rule.Why,
                ["ruledBy"] = rule.RuledBy,
            })]),
        };
    }

    private static IEnumerable<string> ResourceNames(IReadOnlyList<LockTicket> tickets, ResourceTable table) =>
        table.Rules.Where(rule => !rule.Name.EndsWith(":*", StringComparison.Ordinal)).Select(rule => rule.Name)
            .Concat(tickets.SelectMany(ticket => ticket.Claims).Select(claim => claim.Resource))
            .Distinct(StringComparer.Ordinal);

    private static JsonArray Using(IEnumerable<LockTicket> tickets, string resource) =>
        new([.. tickets
            .Select(ticket => (Ticket: ticket, Claim: ticket.Claims.FirstOrDefault(claim => claim.Resource == resource)))
            .Where(entry => entry.Claim is not null)
            .Select(entry => (JsonNode?)new JsonObject
            {
                ["who"] = entry.Ticket.Who,
                ["purpose"] = entry.Ticket.Purpose,
                ["amount"] = entry.Claim!.Amount,
            })]);

    private static JsonArray Names(IEnumerable<ResourceClaim> scope) =>
        new([.. scope.Select(claim => (JsonNode?)claim.ToString())]);

    private static JsonObject Public(LockHolder holder) => new()
    {
        ["who"] = holder.Who,
        ["purpose"] = holder.Purpose,
        ["mode"] = holder.Mode.ToString().ToLowerInvariant(),
        ["requested"] = holder.RequestedUtc.ToString("o", CultureInfo.InvariantCulture),
        ["granted"] = holder.GrantedUtc?.ToString("o", CultureInfo.InvariantCulture),
        ["pid"] = holder.ProcessId,
        ["cwd"] = holder.WorkingDirectory,
        ["reason"] = holder.Reason,
        ["scope"] = Names(holder.Claims),
        ["card"] = holder.Card,
        ["commit"] = holder.Commit,
        ["command"] = holder.Command,
        ["overtaken"] = holder.Overtaken,
        ["told"] = holder.Told,
    };

    private static JsonObject Problem(string detail) =>
        new() { ["status"] = "refused", ["detail"] = detail };

    private static McpResponse Json(int status, JsonObject body) => new(status, body.ToJsonString());

    private static string? Text(JsonObject request, string name) =>
        request[name] is JsonValue value && value.TryGetValue<string>(out string? text) && !string.IsNullOrWhiteSpace(text)
            ? text.Trim()
            : null;
}
