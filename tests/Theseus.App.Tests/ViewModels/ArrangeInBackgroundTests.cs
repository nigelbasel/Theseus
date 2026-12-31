using Theseus.App.Services;
using Theseus.App.ViewModels;
using Theseus.Model.Layout;

namespace Theseus.Tests.ViewModels;

/// <summary>Arrange windows looks at the desktop, and moves windows, off the window's thread. No real window is touched.</summary>
[TestFixture]
public class ArrangeInBackgroundTests
{
    // No window has this handle, so nothing on the desktop moves.
    private static readonly nint NoWindow = nint.MaxValue;

    private readonly Queue<(string What, Func<Action> Work)> _asked = new();
    private List<TaskCompletionSource> _done = null!;
    private List<TerminalWindow> _terminals = null!;
    private ArrangeViewModel _arrange = null!;

    [SetUp]
    public void SetUp()
    {
        _asked.Clear();
        _done = [];
        _terminals = [Terminal("Forms")];
        _arrange = new ArrangeViewModel(() => [.. _terminals], (what, work) =>
        {
            _asked.Enqueue((what, work));
            TaskCompletionSource done = new();
            _done.Add(done);

            return done.Task;
        });
    }

    [Test]
    public void Open_ShowsTheWindow_OnceTheDesktopHasBeenLookedAt()
    {
        _arrange.OpenCommand.Execute(null);
        bool before = _arrange.IsOpen;
        Finish();

        Assert.That((before, _arrange.IsOpen, _arrange.Groups.Count), Is.EqualTo((false, true, 1)));
    }

    [Test]
    public void AnOlderLook_NeverReplacesANewerOne()
    {
        _arrange.RefreshCommand.Execute(null);
        Action older = _asked.Dequeue().Work();
        _terminals.Add(Terminal("Search"));
        _arrange.RefreshCommand.Execute(null);
        _asked.Dequeue().Work()();

        older();

        Assert.That(_arrange.Groups, Has.Count.EqualTo(2));
    }

    [Test]
    public void ASecondArrange_IsNotOfferedWhileTheFirstMovesWindows()
    {
        _arrange.RefreshCommand.Execute(null);
        Finish();

        _arrange.ApplyCommand.Execute(null);
        bool meanwhile = _arrange.ApplyCommand.CanExecute(null);
        string doing = _asked.Peek().What;
        Finish();

        Assert.That((meanwhile, _arrange.ApplyCommand.CanExecute(null), doing), Is.EqualTo((false, true, "Moving the terminal windows…")));
        Assert.That(_arrange.Outcome, Does.StartWith("Placed 0 window(s); 1 would not move."));
    }

    private void Finish()
    {
        int index = _done.Count - _asked.Count;
        _asked.Dequeue().Work()();
        _done[index].SetResult();
    }

    private static TerminalWindow Terminal(string tab) => new(NoWindow, new LayoutRect(0, 0, 1200, 800), false, [tab]);
}
