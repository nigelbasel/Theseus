using Theseus.App.ViewModels;
using Theseus.Model.Projects;
using Theseus.Model.Settings;
using Theseus.Tests.Projects;
using Theseus.ViewModels.Primitives;

namespace Theseus.Tests.ViewModels;

/// <summary>
/// Focus lead with no lead running says so and offers Start the project, naming the project's stop when it is stopped,
/// instead of being a key or button that does nothing.
/// </summary>
[TestFixture]
public class LeadFocusTests
{
    private const string Git22 = "git-22";

    private readonly List<string> _asked = new List<string>();
    private readonly List<string> _notices = new List<string>();
    private int _focused;
    private int _started;

    [SetUp]
    public void SetUp()
    {
        _asked.Clear();
        _notices.Clear();
        _focused = 0;
        _started = 0;
    }

    [Test]
    public void ALeadWithASession_IsFocused_WithoutAsking()
    {
        LeadFocus focus = Focus(hasSession: true, confirm: true);

        focus.Run();

        Assert.That((_focused, _asked.Count, focus.ToolTip), Is.EqualTo((1, 0, "Bring Theseus's terminal forward")));
    }

    [Test]
    public void ALeadWithNoSession_AsksToStartTheProject_AndStartsItWhenTheOwnerSaysSo()
    {
        LeadFocus focus = Focus(hasSession: false, confirm: true);

        focus.Run();

        Assert.Multiple(() =>
        {
            Assert.That(_asked, Is.EqualTo(new[] { "Theseus is not running. Start Bug fixing?" }));
            Assert.That((_focused, _started), Is.EqualTo((0, 1)));
            Assert.That(focus.ToolTip, Is.EqualTo("Theseus is not running: Focus lead offers to start Bug fixing"));
        });
    }

    [Test]
    public void ALeadWithNoSession_InAStoppedProject_SaysTheProjectIsStopped()
    {
        LeadFocus focus = Focus(hasSession: false, confirm: false, stopped: true);

        focus.Run();

        Assert.Multiple(() =>
        {
            Assert.That(_asked.Single(), Is.EqualTo("Theseus is not running. Bug fixing is stopped since 6 Dec: Let it run to start it again. Start Bug fixing?"));
            Assert.That(_started, Is.Zero, "the owner said no");
        });
    }

    [Test]
    public void ALeadWithNoSession_WhoseProjectCannotStart_SaysWhyOnTheStatusBar()
    {
        LeadFocus focus = Focus(hasSession: false, confirm: true, canStart: false);

        focus.Run();

        Assert.That((_started, _notices.Count), Is.EqualTo((0, 1)));
    }

    [Test]
    public void AProjectWithNoLeadCard_HasFocusLeadOff_AndSaysWhy()
    {
        ProjectCardViewModel project = new ProjectCardViewModel("bug-fixing", "Bug fixing");
        LeadFocus focus = new LeadFocus(project, null, new Command(_ => { }), (_, _, _) => true, _ => { });

        Assert.That((focus.NewCommand(project).CanExecute(null), focus.ToolTip), Is.EqualTo((false, "This project has no lead card on the board")));
    }

    private LeadFocus Focus(bool hasSession, bool confirm, bool stopped = false, bool canStart = true)
    {
        ProjectCardViewModel project = new ProjectCardViewModel("bug-fixing", "Bug fixing")
        {
            StartCommand = new Command(_ => _started++, _ => canStart),
        };

        if (stopped)
        {
            TheseusSettings settings = ProjectStops.Stop(TheseusSettings.Default, "bug-fixing", new ProjectStopping(new DateTimeOffset(2026, 12, 6, 12, 0, 0, TimeSpan.Zero)));
            project.Standing = new ProjectStanding(settings, "bug-fixing", "Bug fixing", _ => false, new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.Zero));
        }

        WorkstreamCardViewModel lead = new WorkstreamCardViewModel(ProjectCards.Card(Git22) with { Title = "Theseus" });

        return new LeadFocus(project, lead, new Command(_ => _focused++, _ => hasSession),
            (_, question, _) => { _asked.Add(question); return confirm; }, _notices.Add);
    }
}
