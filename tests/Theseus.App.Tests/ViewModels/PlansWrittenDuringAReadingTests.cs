using Theseus.App.ViewModels;
using Theseus.Model.Domain;
using Theseus.Model.Persistence;

namespace Theseus.Tests.ViewModels;

/// <summary>A reading of the plans that was under way when one was written never undoes that write in memory.</summary>
[TestFixture]
public class PlansWrittenDuringAReadingTests
{
    private string _folder = null!;
    private RememberedPlans _plans = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(Path.GetTempPath(), "theseus-remembered-plans-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
        _plans = new RememberedPlans(new PlanStore(_folder));
        _plans.Write("forms", Plan("Forms", "the-old-session"));
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    [Test]
    public void APlanChanged_KeepsTheChange()
    {
        PlanReading underWay = _plans.Read();
        _plans.Update("forms", plan => plan with { ResumeSessionId = "the-new-session" });

        PlanReading taken = _plans.Take(underWay);

        Assert.That((taken.Plans["forms"].ResumeSessionId, _plans.Last!.Plans["forms"].ResumeSessionId),
            Is.EqualTo(("the-new-session", "the-new-session")));
    }

    [Test]
    public void APlanAdded_IsThere_AndOneDeleted_IsNot()
    {
        PlanReading underWay = _plans.Read();
        _plans.TryAdd("spike", Plan("Spike", null));
        _plans.Delete("forms");

        Assert.That(_plans.Take(underWay).Plans.Keys, Is.EqualTo(new[] { "spike" }));
    }

    [Test]
    public void AReadingBegunAfterTheWrite_IsTakenAsRead_SoAChangeMadeOutsideTheseusShows()
    {
        _plans.Update("forms", plan => plan with { Title = "Written here" });
        new PlanStore(_folder).Write("forms", Plan("Edited by hand", null));

        Assert.That(_plans.Take(_plans.Read()).Plans["forms"].Title, Is.EqualTo("Edited by hand"));
    }

    [Test]
    public void ACardStartedWhileTheBoardIsRead_KeepsItsNewSession()
    {
        using ShellFixture fixture = new(new DateTimeOffset(2026, 12, 30, 9, 0, 0, TimeSpan.Zero));
        fixture.Card("forms", resumes: "the-old-session");
        BoardViewModel board = fixture.Shell.Board;
        fixture.Shell.Reconcile.Run();
        Action land = board.Reading()();
        board.Plans.Update("forms", plan => plan with { ResumeSessionId = "the-new-session" });

        land();

        Assert.That(board.Card("forms")!.Workstream.LastSessionId, Is.EqualTo("the-new-session"));
    }

    private static SessionPlan Plan(string title, string? resumes) =>
        new(1, title, "#208DD7", @"C:\work", [], resumes, "2026-12-30T09:00:00", "Carry on.");
}
