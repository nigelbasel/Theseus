using Theseus.App.ViewModels;
using Theseus.Model.Domain;
using Theseus.Model.Projects;

namespace Theseus.Tests.ViewModels;

[TestFixture]
public class BoardSnapshotReadingTests
{
    private static readonly DateTimeOffset Nine = new(2026, 12, 9, 9, 0, 0, TimeSpan.Zero);

    [Test]
    public void ACardNotShown_IsPlacedInItsProject_AsTheProjectFilesHaveIt()
    {
        BoardSnapshot snapshot = Read(Card("lead"), key => key == "lead" ? new ProjectMember("theseus", "lead") : null);

        Assert.That((snapshot.Card("lead")?.Workstream.Project, snapshot.Card("lead")?.Workstream.Slug), Is.EqualTo(("theseus", "lead")));
    }

    [Test]
    public void ACardNotShown_InNoProject_StaysInNone()
    {
        BoardSnapshot snapshot = Read(Card("adhoc"), _ => null);

        Assert.That(snapshot.Card("adhoc")?.Workstream.Project, Is.Null);
    }

    [Test]
    public void ACardNotShown_WhosePlanNamesItsProject_KeepsIt()
    {
        BoardSnapshot snapshot = Read(Card("piece") with { Project = "other", Slug = "piece" }, _ => new ProjectMember("theseus", "lead"));

        Assert.That(snapshot.Card("piece")?.Workstream.Project, Is.EqualTo("other"));
    }

    [TestCase(false, true)]
    [TestCase(true, false)]
    public void ABoardHoldingNoCurrentCard_WhenThereAreSome_ShowsItsArchive(bool isArchived, bool showsArchive)
    {
        Assert.That(Read(Card("lead") with { IsArchived = isArchived }, _ => null).ShowsArchive, Is.EqualTo(showsArchive));
    }

    private static BoardSnapshot Read(Workstream workstream, Func<string, ProjectMember?> memberOf) =>
        new BoardSnapshotReading(new Dictionary<WorkstreamCardViewModel, string>(), [workstream], _ => null, memberOf, Nine).Read();

    private static Workstream Card(string key) => new Workstream(key, key, "#C0392B", ColorIsManual: true, @"C:\no\such\folder", [],
        "Carry on.", 1, "Today", IsBlocked: false, ReopenTomorrow: false, IsArchived: false, LastSessionId: null, [], null, Nine);
}
