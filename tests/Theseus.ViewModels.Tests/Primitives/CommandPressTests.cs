using Theseus.ViewModels.Primitives;

namespace Theseus.ViewModels.Tests.Primitives;

/// <summary>A press is under way for as long as work begun by its command is, however that work passes between threads.</summary>
[TestFixture]
public class CommandPressTests
{
    [Test]
    public void WorkTheCommandBegins_IsThePresses_UntilItEnds()
    {
        CommandPress? press = null;
        IDisposable? work = null;
        int changes = 0;
        new Command(_ =>
        {
            press = CommandPress.Current;
            press!.Changed += () => changes++;
            work = press.Hold();
        }).Execute(null);
        bool whileItRan = press!.IsUnderWay;
        work!.Dispose();

        Assert.That((whileItRan, press.IsUnderWay, changes), Is.EqualTo((true, false, 2)));
    }

    [Test]
    public async Task WorkBegunAfterAnAwait_IsStillThePresses_WhileEarlierWorkIsUnderWay()
    {
        CommandPress? press = null;
        TaskCompletionSource first = new();
        Task done = Task.CompletedTask;
        IDisposable? second = null;
        new Command(_ =>
        {
            press = CommandPress.Current;
            done = Continue();
        }).Execute(null);
        first.SetResult();
        await done;
        bool afterTheFirst = press!.IsUnderWay;
        second!.Dispose();

        Assert.That((afterTheFirst, press.IsUnderWay), Is.EqualTo((true, false)));

        async Task Continue()
        {
            using IDisposable? work = CommandPress.Current?.Hold();
            await first.Task;
            second = CommandPress.Current?.Hold();
        }
    }

    [Test]
    public async Task ACommandThatAwaits_IsUnderWay_BetweenOneJobAndTheNext()
    {
        CommandPress? press = null;
        TaskCompletionSource between = new();
        new Command(async _ =>
        {
            press = CommandPress.Current;
            press!.Hold()!.Dispose();
            await between.Task;
        }).Execute(null);
        bool whileItWaited = press!.IsUnderWay;
        between.SetResult();
        await between.Task;

        Assert.That(whileItWaited, Is.True);
        Assert.That(() => press.IsUnderWay, Is.False.After(5000, 10));
    }

    [Test]
    public void WorkBegunOnceThePressIsOver_IsNotIts()
    {
        CommandPress? press = null;
        new Command(_ => press = CommandPress.Current).Execute(null);

        Assert.That((press!.Hold(), press.IsUnderWay), Is.EqualTo(((IDisposable?)null, false)));
    }

    [Test]
    public void ACommandThatRunsAnother_IsUnderWay_WhileTheOthersWorkIs()
    {
        CommandPress? outer = null;
        IDisposable? work = null;
        Command inner = new(_ => work = CommandPress.Current?.Hold());
        new Command(_ =>
        {
            outer = CommandPress.Current;
            inner.Execute(null);
        }).Execute(null);
        bool whileItRan = outer!.IsUnderWay;
        work!.Dispose();

        Assert.That((whileItRan, outer.IsUnderWay, CommandPress.Current), Is.EqualTo((true, false, (CommandPress?)null)));
    }

    [Test]
    public void AnAsyncCommand_IsUnderWay_UntilItsWorkIsDone()
    {
        CommandPress? press = null;
        TaskCompletionSource work = new();
        new AsyncCommand(async _ =>
        {
            press = CommandPress.Current;
            await work.Task;
        }, _ => { }).Execute(null);
        bool whileItRan = press!.IsUnderWay;
        work.SetResult();

        Assert.That(whileItRan, Is.True);
        Assert.That(() => press.IsUnderWay, Is.False.After(5000, 10));
    }
}
