using Theseus.Model.Domain;
using Theseus.Model.Projects;
using Theseus.Model.Settings;

namespace Theseus.Tests.Projects;

/// <summary>Every launch is sorted by one rule: a closed project starts nothing, a stopped one only what the owner starts.</summary>
[TestFixture]
public class StartsHeldBackTests
{
    private static readonly DateTimeOffset Nine = new(2026, 12, 17, 9, 0, 0, TimeSpan.Zero);

    [Test]
    public void ACardOfAStoppedProject_IsHeldBack_AndTheStartSaysWhy()
    {
        TheseusSettings settings = ProjectStops.Stop(TheseusSettings.Default, "p", new ProjectStopping(Nine));

        StartsHeldBack start = new StartsHeldBack(settings, [Card("a", "p"), Card("b", null), Card("c", "q")], byOwner: false, name => $"Project {name}");

        Assert.Multiple(() =>
        {
            Assert.That(start.Free.Select(card => card.Key), Is.EqualTo(new[] { "b", "c" }));
            Assert.That(start.Said, Is.EqualTo("Not started: Card a. Project p is stopped, so it waits: only you start it, with Let it run or its own Start."));
        });
    }

    [Test]
    public void ACardOfAProjectStillStopping_IsHeldBack()
    {
        TheseusSettings settings = TheseusSettings.Default with
        {
            ProjectRunStates = new Dictionary<string, IReadOnlyList<string>> { ["p"] = ["other"] },
        };

        Assert.That(new StartsHeldBack(settings, [Card("a", "p")], byOwner: false, name => name).Free, Is.Empty);
    }

    [Test]
    public void TheOwnersOwnStart_OfACardOfAStoppedProject_GoesAhead()
    {
        TheseusSettings settings = ProjectStops.Stop(TheseusSettings.Default, "p", new ProjectStopping(Nine));

        StartsHeldBack start = new StartsHeldBack(settings, [Card("a", "p")], byOwner: true, name => name);

        Assert.That((start.Free.Count, start.Said), Is.EqualTo((1, (string?)null)));
    }

    [Test]
    public void ACardOfAClosedProject_IsHeldBack_EvenWhenTheOwnerStartsIt()
    {
        TheseusSettings settings = ProjectClosures.Close(TheseusSettings.Default, "p", new ProjectClosure(ProjectClosureKind.Closed, Nine));

        StartsHeldBack start = new StartsHeldBack(settings, [Card("a", "p")], byOwner: true, name => name);

        Assert.That((start.Free.Count, start.Said), Is.EqualTo((0, "Not started: Card a. Its project is closed: reopen it from Archived on the board first.")));
    }

    private static Workstream Card(string key, string? project) => ProjectCards.Card(key) with { Title = $"Card {key}", Project = project };
}
