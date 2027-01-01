using Theseus.App.Services;
using Theseus.App.ViewModels;
using Theseus.Model.Mcp;

namespace Theseus.Tests.Mcp;

[TestFixture]
public class DispatchedWorkstreamControlTests
{
    private static readonly BoardPatience Patience = new(TimeSpan.FromMilliseconds(200));

    private BoardThread _board = null!;
    private ManualResetEventSlim _free = null!;
    private readonly List<string> _told = [];

    [SetUp]
    public void SetUp()
    {
        _board = new BoardThread();
        _free = new ManualResetEventSlim(false);
        _told.Clear();
    }

    [TearDown]
    public void TearDown()
    {
        _free.Set();
        _board.Dispose();
        _free.Dispose();
    }

    [Test]
    public void AStartPastItsPatience_IsUnderWay_AndTheCallerIsToldItWasDone()
    {
        _board.BusyUntil(_free);
        DispatchedWorkstreamControl control = Control(new Answering(null));

        Assert.That(() => control.Start("card", null, "lead"), Throws.TypeOf<BoardBusyException>().With.Message.Contain("under way"));
        _free.Set();

        Assert.That(() => _told, Is.Not.Empty.After(5000, 20));
        Assert.That(_told.Single(), Is.EqualTo("lead: The start of card was done once the board was free."));
    }

    [Test]
    public void AStopPastItsPatience_ThatTheBoardRefuses_TellsTheCallerWhy()
    {
        _board.BusyUntil(_free);
        DispatchedWorkstreamControl control = Control(new Answering("it is not running"));

        Assert.That(() => control.Stop("card", "lead"), Throws.TypeOf<BoardBusyException>());
        _free.Set();

        Assert.That(() => _told, Is.Not.Empty.After(5000, 20));
        Assert.That(_told.Single(), Is.EqualTo("lead: The stop of card was not done: it is not running"));
    }

    [Test]
    public void APausePastItsPatience_ThatFails_TellsTheCallerItDidNotFinish()
    {
        _board.BusyUntil(_free);
        DispatchedWorkstreamControl control = Control(new Failing());

        Assert.That(() => control.Pause("card", "lead", null), Throws.TypeOf<BoardBusyException>());
        _free.Set();

        Assert.That(() => _told, Is.Not.Empty.After(5000, 20));
        Assert.That(_told.Single(), Is.EqualTo("lead: The pause of card did not finish: the plan file is locked."));
    }

    [Test]
    public void AResumeWithinItsPatience_AnswersAtOnce_AndTellsNothingLater()
    {
        DispatchedWorkstreamControl control = Control(new Answering("it is archived"));

        Assert.That(control.Resume("card", null, "lead"), Is.EqualTo("it is archived"));
        Assert.That(_told, Is.Empty);
    }

    private DispatchedWorkstreamControl Control(IBoardWorkstreamControl inner) =>
        new(inner, _board.Dispatcher, Patience, (caller, text) => _told.Add($"{caller}: {text}"));

    private sealed class Answering(string? answer) : IBoardWorkstreamControl
    {
        public Task<string?> Start(string key, string? instruction, string caller) => Task.FromResult(answer);

        public Task<string?> Stop(string key, string caller) => Task.FromResult(answer);

        public Task<string?> Pause(string key, string caller, string? reason) => Task.FromResult(answer);

        public Task<string?> Resume(string key, string? instruction, string caller) => Task.FromResult(answer);
    }

    private sealed class Failing : IBoardWorkstreamControl
    {
        public Task<string?> Start(string key, string? instruction, string caller) => throw new IOException("the plan file is locked");

        public Task<string?> Stop(string key, string caller) => throw new IOException("the plan file is locked");

        public Task<string?> Pause(string key, string caller, string? reason) => throw new IOException("the plan file is locked");

        public Task<string?> Resume(string key, string? instruction, string caller) => throw new IOException("the plan file is locked");
    }
}
