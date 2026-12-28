using System.Text.Json.Nodes;
using Theseus.Model.Abstractions;
using Theseus.Model.Attention;
using Theseus.Model.Domain;
using Theseus.Model.Links;
using Theseus.Model.Mcp;

namespace Theseus.Tests.Mcp;

/// <summary>report_back refuses a report back that does not say what was left out.</summary>
[TestFixture]
public class McpReportSectionsTests
{
    private const string Output = @"C:\work\login\REPORT.md";
    private static readonly DateTimeOffset Nine = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);

    private string _directory = string.Empty;
    private LinkBook _book = null!;
    private WorkstreamRole _role;
    private string? _text;
    private McpHandler _handler = null!;

    [SetUp]
    public void SetUp()
    {
        _directory = Path.Combine(Path.GetTempPath(), $"theseus-sections-{Guid.NewGuid():N}");
        _book = new LinkBook(new LinkStateStore(Path.Combine(_directory, "links.json")), new FixedClock(Nine));
        _role = WorkstreamRole.None;
        _text = "# Report";
        _handler = new McpHandler(new WorkLog(Path.Combine(_directory, "work.jsonl")), () => [],
            sessionId => new McpSession(sessionId, "login", "Login"), () => Nine, TimeZoneInfo.Utc, links: _book,
            board: () => new BoardSnapshot([Card("login", _role), Card("lead", WorkstreamRole.None)], Nine))
        {
            DocumentTextOf = _ => _text,
        };
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Test]
    public void AReportBackWithoutTheSection_IsRefused_AndNotRecorded()
    {
        ReportsBack();

        JsonNode result = ReportBack();

        Assert.That(result["isError"]!.GetValue<bool>(), Is.True);
        Assert.That(Text(result), Does.Contain("Not done, skipped or worked around"));
        Assert.That(Reported, Is.False);
    }

    [Test]
    public void AReportBackWithTheSection_IsRecorded()
    {
        ReportsBack();
        _text = "## Not done, skipped or worked around\n\nNothing";

        Assert.That(ReportBack()["isError"]!.GetValue<bool>(), Is.False);
        Assert.That(Reported, Is.True);
    }

    [Test]
    public void AReportBackThatCannotBeRead_IsRefused_NamingTheFile()
    {
        ReportsBack();
        _text = null;

        Assert.That(Text(ReportBack()), Does.Contain($"{Output} cannot be read"));
        Assert.That(Reported, Is.False);
    }

    [Test]
    public void AHandOver_IsNotHeldToIt()
    {
        _book.Add(LinkKind.HandsOver, "login", "lead", output: Output);

        Assert.That(ReportBack()["isError"]!.GetValue<bool>(), Is.False);
    }

    [TestCase(WorkstreamRole.Verifier)]
    [TestCase(WorkstreamRole.Reviewer)]
    [TestCase(WorkstreamRole.Tester)]
    public void ACheckingCard_IsNotHeldToIt(WorkstreamRole role)
    {
        ReportsBack();
        _role = role;

        Assert.That(ReportBack()["isError"]!.GetValue<bool>(), Is.False);
    }

    private bool Reported => _book.Active.Any(link => link.LatestReport is not null);

    private void ReportsBack()
    {
        _book.Add(LinkKind.HandsOver, "lead", "login");
        _book.Add(LinkKind.ReportsBack, "login", "lead", output: Output);
    }

    private JsonNode ReportBack()
    {
        JsonObject request = new()
        {
            ["jsonrpc"] = "2.0",
            ["id"] = 1,
            ["method"] = "tools/call",
            ["params"] = new JsonObject { ["name"] = "report_back", ["arguments"] = new JsonObject { ["document"] = Output, ["summary"] = "Built." } },
        };

        return JsonNode.Parse(_handler.Handle("session-1", request.ToJsonString(), null).Body!)!["result"]!;
    }

    private static string Text(JsonNode result) => result["content"]![0]!["text"]!.GetValue<string>();

    private static BoardSnapshotCard Card(string key, WorkstreamRole role) =>
        new(new Workstream(key, key, "#208DD7", false, @"C:\work", [], "Carry on.", 0, "New", false, false, false, null, [], null, Nine) { Role = role },
            $@"C:\work\HANDOFF-{key}.md", SessionLifecycle.Running, true, false, null, false);

    private sealed class FixedClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow => now;
    }
}
