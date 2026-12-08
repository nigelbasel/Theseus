using Theseus.Model.Projects;
using Theseus.Model.Settings;

namespace Theseus.Tests.Projects;

/// <summary>
/// Whether a project is running, stopping or stopped, as its card, its tab and All projects say it, with Let it run.
/// </summary>
[TestFixture]
public class ProjectStandingTests
{
    private static readonly DateTimeOffset SixDecember = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset EighthDecember = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    [Test]
    public void AProjectNeverStopped_IsRunning_AndSaysNothing()
    {
        ProjectStanding standing = new ProjectStanding(TheseusSettings.Default, "bug-fixing", "Bug fixing", _ => false, EighthDecember);

        Assert.Multiple(() =>
        {
            Assert.That(standing.Kind, Is.EqualTo(ProjectStandingKind.Running));
            Assert.That(standing.Line, Is.Empty);
            Assert.That(standing.IsHeld, Is.False);
        });
    }

    [Test]
    public void AProjectStoppedWithNoSessionLeft_SaysStoppedSinceItsDate()
    {
        TheseusSettings settings = Stopped(runState: ["a", "b"]);

        ProjectStanding standing = new ProjectStanding(settings, "bug-fixing", "Bug fixing", _ => false, EighthDecember);

        Assert.Multiple(() =>
        {
            Assert.That(standing.Kind, Is.EqualTo(ProjectStandingKind.Stopped));
            Assert.That(standing.Line, Is.EqualTo("Stopped since 6 Dec"));
            Assert.That(standing.Hold, Is.EqualTo("Bug fixing is stopped since 6 Dec: Let it run to start it again."));
        });
    }

    [Test]
    public void AProjectStoppedWhileItsCardsStillHandOver_SaysHowManySessionsAreStillToEnd()
    {
        TheseusSettings settings = Stopped(runState: ["a", "b", "c"]);

        ProjectStanding standing = new ProjectStanding(settings, "bug-fixing", "Bug fixing", key => key is "a" or "c", EighthDecember);

        Assert.Multiple(() =>
        {
            Assert.That(standing.Kind, Is.EqualTo(ProjectStandingKind.Stopping));
            Assert.That(standing.Line, Is.EqualTo("Stopping: 2 of 3 sessions still to end"));
            Assert.That(standing.Hold, Is.EqualTo("Bug fixing is stopping: 2 of 3 sessions still to end."));
        });
    }

    [Test]
    public void AProjectStoppedWithNothingRunning_IsStopped()
    {
        TheseusSettings settings = Stopped(runState: null);

        ProjectStanding standing = new ProjectStanding(settings, "bug-fixing", "Bug fixing", _ => true, EighthDecember);

        Assert.That(standing.Line, Is.EqualTo("Stopped since 6 Dec"));
    }

    [Test]
    public void AProjectWithOnlyARunState_IsStopped_WithNoDateToGive()
    {
        TheseusSettings settings = TheseusSettings.Default with
        {
            ProjectRunStates = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase) { ["bug-fixing"] = ["a"] },
        };

        ProjectStanding standing = new ProjectStanding(settings, "Bug-Fixing", "Bug fixing", _ => false, EighthDecember);

        Assert.Multiple(() =>
        {
            Assert.That(standing.Line, Is.EqualTo("Stopped"));
            Assert.That(standing.Hold, Is.EqualTo("Bug fixing is stopped: Let it run to start it again."));
        });
    }

    [Test]
    public void AProjectStartedAgainWhileLocksAreStillToRelease_IsRunning()
    {
        TheseusSettings settings = Stopped(runState: null);
        settings = ProjectStops.Resume(settings, "bug-fixing").Settings;

        ProjectStanding standing = new ProjectStanding(settings, "bug-fixing", "Bug fixing", _ => false, EighthDecember);

        Assert.That(standing.Kind, Is.EqualTo(ProjectStandingKind.Running));
    }

    [Test]
    public void ARunningProjectWithCardsStillStarting_IsStarting_AndSaysHowMany()
    {
        ProjectStanding standing = new ProjectStanding(TheseusSettings.Default, "bug-fixing", "Bug fixing", _ => false, EighthDecember,
            ["a", "b", "c"], key => key is "a" or "b");

        Assert.Multiple(() =>
        {
            Assert.That((standing.Kind, standing.IsChanging, standing.IsHeld), Is.EqualTo((ProjectStandingKind.Starting, true, false)));
            Assert.That(standing.Line, Is.EqualTo("Starting: 2 sessions still to start"));
            Assert.That(standing.Hold, Is.EqualTo("Bug fixing is starting: 2 sessions still to start."));
        });
    }

    [Test]
    public void AStopInAnEarlierYear_GivesTheYear()
    {
        TheseusSettings settings = Stopped(runState: null);

        ProjectStanding standing = new ProjectStanding(settings, "bug-fixing", "Bug fixing", _ => false, new DateTimeOffset(2027, 1, 4, 12, 0, 0, TimeSpan.Zero));

        Assert.That(standing.Line, Is.EqualTo("Stopped since 6 Dec 2026"));
    }

    private static TheseusSettings Stopped(IReadOnlyList<string>? runState)
    {
        TheseusSettings settings = ProjectStops.Stop(TheseusSettings.Default, "bug-fixing",
            new ProjectStopping(SixDecember) { PendingLockCards = ["a", "b", "c"] });

        return runState is null
            ? settings
            : settings with
            {
                ProjectRunStates = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase) { ["bug-fixing"] = runState },
            };
    }
}
