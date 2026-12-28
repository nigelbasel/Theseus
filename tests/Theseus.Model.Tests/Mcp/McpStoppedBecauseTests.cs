using System.Text.Json.Nodes;
using Theseus.Model.Mcp;
using Theseus.Model.Projects;
using Theseus.Model.Questions;
using Theseus.Model.Waits;

namespace Theseus.Tests.Mcp;

/// <summary>A session stops because the spec and the tests disagree, and the wait says so.</summary>
[TestFixture]
public class McpStoppedBecauseTests
{
    private static readonly DateTimeOffset Nine = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);
    private static readonly McpSession Session = new("11111111-2222-3333-4444-555555555555", "login", "Login");

    private string _directory = string.Empty;
    private OwnerQuestionStore _store = null!;

    [SetUp]
    public void SetUp()
    {
        _directory = Path.Combine(Path.GetTempPath(), $"theseus-stopped-{Guid.NewGuid():N}");
        _store = new OwnerQuestionStore(_directory);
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
    public void TheReason_IsKeptWithTheQuestion_AndShownInWaitsForYou()
    {
        (string text, bool isError) = Ask("the spec and the tests disagree");

        OwnerQuestion question = _store.Read(Session.SessionId)!;
        WaitQuestion wait = WaitQuestions.For(new CardQuestionWait("login", "Login", null, question).Item)!;

        Assert.That(isError, Is.False, text);
        Assert.That(question.StoppedBecause, Is.EqualTo(StopReason.SpecAndTestsDisagree));
        Assert.That(wait.Question, Is.EqualTo("Should a blank name be refused?"));
        Assert.That(wait.Why, Does.StartWith("It stopped because the spec and the tests disagree."));
        Assert.That(QuestionWords.Detail(question), Does.Contain("Why: It stopped because the spec and the tests disagree."));
    }

    [Test]
    public void AReasonTheseusDoesNotKnow_IsRefused_NamingTheOnesItDoes()
    {
        (string text, bool isError) = Ask("it is late");

        Assert.That(isError, Is.True);
        Assert.That(text, Does.Contain("the spec and the tests disagree"));
        Assert.That(_store.Read(Session.SessionId), Is.Null);
    }

    [Test]
    public void AQuestionWithNoNamedReason_ReadsAsBefore()
    {
        Ask(null);

        Assert.That(WaitQuestions.For(new CardQuestionWait("login", "Login", null, _store.Read(Session.SessionId)).Item)!.Why,
            Does.StartWith("It does nothing until you answer."));
    }

    private (string Text, bool IsError) Ask(string? because)
    {
        JsonObject arguments = new()
        {
            ["question"] = "Should a blank name be refused?",
            ["options"] = new JsonArray("Refuse it, as the spec says", "Allow it, as the test expects"),
        };

        if (because is not null)
        {
            arguments["stopped_because"] = because;
        }

        return new AskOwnerTool(_store, () => Nine).Call(Session, arguments);
    }
}
