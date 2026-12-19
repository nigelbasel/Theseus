using Theseus.App.ViewModels;
using Theseus.Model.Links;
using Theseus.Model.Running;
using Theseus.ViewModels.Primitives;

namespace Theseus.Tests.ViewModels;

/// <summary>
/// A start that was refused stays on Waiting for you, with why, until the card starts or the owner dismisses it, so a
/// refusal is never only in the log; and the project toolbar's commands ask again whether they can run as the board
/// changes, so a project that becomes startable does not stay greyed.
/// </summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
public class WaitingStartRefusalTests
{
    [Test]
    public void ARefusedStart_IsCountedAsWaitingForYou()
    {
        WaitingForYouViewModel waiting = new();

        waiting.SetStartRefusals([Row("mfa", "No clone of notes was found in the clones folder.")]);

        Assert.That((waiting.Count, waiting.TabText, waiting.IsEmpty), Is.EqualTo((1, "Waiting for you (1)", false)));
    }

    [Test]
    public void TakingTheRefusalsAway_EmptiesTheList_AndSaysSo()
    {
        WaitingForYouViewModel waiting = new();
        waiting.SetStartRefusals([Row("mfa", "why")]);
        int changes = 0;
        waiting.CountChanged += (_, _) => changes++;

        waiting.SetStartRefusals([]);

        Assert.That((waiting.Count, changes), Is.EqualTo((0, 1)));
    }

    [Test]
    public void TheSameRefusalsAgain_ChangeNothing()
    {
        WaitingForYouViewModel waiting = new();
        waiting.SetStartRefusals([Row("mfa", "why")]);
        int changes = 0;
        waiting.CountChanged += (_, _) => changes++;

        waiting.SetStartRefusals([Row("mfa", "why")]);

        Assert.That(changes, Is.Zero);
    }

    [Test]
    public void ARowWithNoProject_OffersNoProjectFile()
    {
        Assert.That(Row("mfa", "why").HasProjectFile, Is.False);
        Assert.That((Row("mfa", "why") with { OpenProjectFile = new Command(_ => { }) }).HasProjectFile, Is.True);
    }

    [Test]
    public void TheProjectToolbarsStartAndStop_AskAgain_WhenTheBoardIsRefreshed()
    {
        using ShellFixture fixture = new(new DateTimeOffset(2026, 12, 4, 9, 0, 0, TimeSpan.Zero));
        int asked = 0;
        fixture.Shell.ProjectStartCommand.CanExecute(null);
        fixture.Shell.ProjectStopCommand.CanExecute(null);
        fixture.Shell.ProjectStartCommand.CanExecuteChanged += (_, _) => asked++;
        fixture.Shell.ProjectStopCommand.CanExecuteChanged += (_, _) => asked++;

        fixture.Shell.Refresh();

        Assert.That(asked, Is.GreaterThanOrEqualTo(2));
    }

    [Test]
    public void ACardADutyStarts_AfterItsStartWasRefused_WaitsNoLonger()
    {
        using ShellFixture fixture = new(new DateTimeOffset(2026, 12, 4, 9, 0, 0, TimeSpan.Zero));
        fixture.Card("step");
        fixture.Shell.Refresh();
        LinkBook links = new(new LinkStateStore(Path.Combine(fixture.Folders.Data, "links.json")), fixture.Clock);
        fixture.Shell.Chains = new ChainsViewModel(links, () => [.. fixture.Shell.Board.Cards], () => "briefs", fixture.Shell.Refresh, _ => { });
        fixture.Processes.Takes = () => throw new InvalidOperationException("Access is denied");
        fixture.Shell.StartCardCommand.Execute(fixture.Shell.Board.Card("step"));
        Assert.That(fixture.Shell.Chains.WaitingForYou.StartRefusals.Select(row => row.Key), Is.EqualTo(new[] { "step" }));

        fixture.Processes.Takes = () => TimeSpan.Zero;
        RunRequestOutcome outcome = fixture.Shell.Request(new RunRequest("step", RunReason.Duty, "a duty"));

        Assert.That(outcome, Is.Not.InstanceOf<RunRefused>());
        Assert.That(fixture.Shell.Chains.WaitingForYou.StartRefusals, Is.Empty);
    }

    private static WaitingStartRefusalRow Row(string key, string reason) => new(key, key, reason, new Command(_ => { }));
}
