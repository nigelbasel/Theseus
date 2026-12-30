using Theseus.App.ViewModels;
using Theseus.Model.Sessions;

namespace Theseus.Tests.ViewModels;

/// <summary>A plan written since the board last read them is what the board shows when another card is saved.</summary>
[TestFixture]
public class PlansWrittenSinceTheLastReadTests
{
    private ShellFixture _fixture = null!;

    private BoardViewModel Board => _fixture.Shell.Board;

    [SetUp]
    public void SetUp()
    {
        _fixture = new ShellFixture(new DateTimeOffset(2026, 12, 30, 9, 0, 0, TimeSpan.Zero));
        _fixture.Card("started", resumes: "the-old-session");
        _fixture.Card("archived");
        _fixture.Shell.Reconcile.Run();
    }

    [TearDown]
    public void TearDown() => _fixture.Dispose();

    [Test]
    public void ACardsNewSession_Stays_WhenAnotherCardIsArchived()
    {
        Board.RememberSession("started", "the-new-session");
        new ResumePoint(Board.Plans).Remember("started", "the-new-session");

        Board.SetArchived(Board.Card("archived")!, true);

        Assert.That(Board.Card("started")!.Workstream.LastSessionId, Is.EqualTo("the-new-session"));
    }

    [Test]
    public void AFolderAddedToACardsPlan_Stays_WhenAnotherCardIsArchived()
    {
        Board.Plans.Update("started", plan => plan with { AddDirs = [@"C:\work\added"] });

        Board.SetArchived(Board.Card("archived")!, true);

        Assert.That(Board.Card("started")!.Workstream.AddDirectories, Is.EqualTo(new[] { @"C:\work\added" }));
    }

    [Test]
    public void APlanThatCouldNotBeChanged_IsNotRemembered()
    {
        Board.Plans.Update("no-such-card", plan => plan with { Title = "Made up" });

        Assert.That(Board.LastPlans!.Plans.Keys, Is.EquivalentTo(new[] { "started", "archived" }));
    }
}
