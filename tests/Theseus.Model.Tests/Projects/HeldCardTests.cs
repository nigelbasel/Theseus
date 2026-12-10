using Theseus.Model.Domain;
using Theseus.Model.Projects;
using Theseus.Model.Settings;
using Theseus.Tests.Projects;

namespace Theseus.Tests.Projects;

/// <summary>A card's waits are held while it or its project is held, and a stop's time is kept until its session goes.</summary>
[TestFixture]
public class HeldCardTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 16, 0, 0, TimeSpan.Zero);

    [Test]
    public void ARunningCardInARunningProject_HoldsNoWaits()
    {
        Assert.That(new HeldCard(TheseusSettings.Default).HoldsWaitsOf(Card("a", "p")), Is.False);
    }

    [Test]
    public void ABlockedCard_HoldsItsWaits()
    {
        Assert.That(new HeldCard(TheseusSettings.Default).HoldsWaitsOf(Card("a", "p") with { IsBlocked = true }), Is.True);
    }

    [Test]
    public void ACardTheOwnerStopped_HoldsItsWaits()
    {
        TheseusSettings settings = TheseusSettings.Default with { CardsStoppedByOwner = ["a"] };

        Assert.That(new HeldCard(settings).HoldsWaitsOf(Card("a", "p")), Is.True);
    }

    [Test]
    public void ACardOfAStoppedProject_HoldsItsWaits()
    {
        TheseusSettings settings = ProjectStops.Stop(TheseusSettings.Default, "p", new ProjectStopping(Now));

        Assert.That(new HeldCard(settings).HoldsWaitsOf(Card("a", "p")), Is.True);
    }

    [Test]
    public void AStopsTime_IsItsProjectsStop_WhenTheProjectStoppedIt_AndIsForgottenOnceTheSessionHasGone()
    {
        TheseusSettings settings = ProjectStops.Stop(TheseusSettings.Default, "p", new ProjectStopping(Now.AddMinutes(-3)))
            with { ProjectRunStates = new Dictionary<string, IReadOnlyList<string>> { ["p"] = ["a"] } };
        HeldCard held = new HeldCard(settings);

        Assert.Multiple(() =>
        {
            Assert.That(held.StopAskedAt(Card("a", "p"), isLive: true, isStopping: false, known: null, Now), Is.EqualTo(Now.AddMinutes(-3)));
            Assert.That(held.StopAskedAt(Card("a", "p"), isLive: false, isStopping: false, known: Now, Now), Is.Null);
            Assert.That(held.StopAskedAt(Card("b", "q"), isLive: true, isStopping: false, known: null, Now), Is.Null);
            Assert.That(held.StopAskedAt(Card("b", "q"), isLive: true, isStopping: true, known: null, Now), Is.EqualTo(Now));
        });
    }

    [Test]
    public void AProjectStoppingWhileItKeepsARunState_IsHeld_WhateverTheCaseOfItsName()
    {
        TheseusSettings settings = TheseusSettings.Default with { ProjectRunStates = new Dictionary<string, IReadOnlyList<string>> { ["Project"] = ["a"] } };

        Assert.That((new HeldCard(settings).HoldsProject("project"), new HeldCard(settings).HoldsProject("other")), Is.EqualTo((true, false)));
    }

    [Test]
    public void AStoppedProject_IsHeld_AndAResumedOneIsNot()
    {
        TheseusSettings stopped = ProjectStops.Stop(TheseusSettings.Default, "p", new ProjectStopping(Now));

        Assert.That((new HeldCard(stopped).HoldsProject("p"), new HeldCard(ProjectStops.Resume(stopped, "p").Settings).HoldsProject("p")),
            Is.EqualTo((true, false)));
    }

    private static Workstream Card(string key, string project) => ProjectCards.Card(key) with { Project = project };
}
