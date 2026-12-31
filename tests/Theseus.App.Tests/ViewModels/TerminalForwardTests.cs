using Theseus.App.Services;
using Theseus.App.ViewModels;

namespace Theseus.Tests.ViewModels;

[TestFixture]
public class TerminalForwardTests
{
    private readonly List<FocusOutcome> _said = [];
    private TaskCompletionSource<Action> _looked = null!;
    private Func<Action> _look = null!;
    private int _looks;
    private TerminalForward _forward = null!;

    [SetUp]
    public void SetUp()
    {
        _said.Clear();
        _looks = 0;
        _looked = new TaskCompletionSource<Action>();
        _forward = new TerminalForward((_, _) => FocusOutcome.TabSelected, async (_, look) =>
        {
            _looks++;
            _look = look;
            (await _looked.Task)();
        });
    }

    [Test]
    public void NothingIsSaid_UntilTheTerminalIsFound()
    {
        Task bringing = Bring("Cache spike");
        Assert.That((bringing.IsCompleted, _said.Count), Is.EqualTo((false, 0)));

        _looked.SetResult(_look());

        Assert.That(_said, Is.EqualTo(new[] { FocusOutcome.TabSelected }));
    }

    [Test]
    public void ASecondPress_WhileTheFirstIsUnderWay_DoesNothing()
    {
        _ = Bring("Cache spike");
        _ = Bring("Cache spike");
        Assert.That(_looks, Is.EqualTo(1));

        _looked.SetResult(_look());
        _ = Bring("Cache spike");

        Assert.That(_looks, Is.EqualTo(2));
    }

    [Test]
    public void AnotherSession_IsBroughtForward_WhileTheFirstIsUnderWay()
    {
        _ = Bring("Cache spike");
        _ = Bring("Auth research");

        Assert.That(_looks, Is.EqualTo(2));
    }

    private Task Bring(string title) => _forward.Bring(7, title, title, _said.Add);
}
