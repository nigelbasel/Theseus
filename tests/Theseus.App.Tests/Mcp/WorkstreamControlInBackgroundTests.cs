using Theseus.App.Services;
using Theseus.App.ViewModels;
using Theseus.Model.Mcp;

namespace Theseus.Tests.Mcp;

/// <summary>A session's call whose work goes on after the board has taken it: the session waits no longer than its patience.</summary>
[TestFixture]
public class WorkstreamControlInBackgroundTests
{
    private BoardThread _board = null!;

    [SetUp]
    public void SetUp() => _board = new BoardThread();

    [TearDown]
    public void TearDown() => _board.Dispose();

    [Test]
    public void AStartStillOpeningPastItsPatience_IsUnderWay_AndTheCallerIsToldWhyItDidNotOpen()
    {
        Opening inner = new();
        List<string> told = [];
        DispatchedWorkstreamControl control = new(inner, _board.Dispatcher, new BoardPatience(TimeSpan.FromMilliseconds(200)), (caller, text) => told.Add($"{caller}: {text}"));

        Assert.That(() => control.Start("card", null, "lead"), Throws.TypeOf<BoardBusyException>().With.Message.Contain("under way"));
        Assert.That(told, Is.Empty);
        inner.Opened.SetResult("the disk is gone");

        Assert.That(() => told, Is.EqualTo(new[] { "lead: The start of card was not done: the disk is gone" }).After(5000, 20));
    }

    private sealed class Opening : IBoardWorkstreamControl
    {
        public TaskCompletionSource<string?> Opened { get; } = new();

        public Task<string?> Start(string key, string? instruction, string caller) => Opened.Task;

        public Task<string?> Stop(string key, string caller) => Opened.Task;

        public Task<string?> Pause(string key, string caller, string? reason) => Opened.Task;

        public Task<string?> Resume(string key, string? instruction, string caller) => Opened.Task;
    }
}
