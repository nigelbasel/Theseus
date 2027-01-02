using Theseus.Model.Domain;
using Theseus.Model.Links;
using Theseus.Model.Projects;
using static Theseus.Tests.Projects.ProjectViewFixtures;

namespace Theseus.Tests.Projects;

/// <summary>Work already done when a project is first read owes no lessons, for good.</summary>
[TestFixture]
public class DoneBeforeLessonsTests
{
    private TestProjectsFolder _folder = null!;
    private string File => Path.Combine(_folder.Folder, "done-before-lessons.json");

    [SetUp]
    public void SetUp() => _folder = TestProjectsFolder.Create();

    [TearDown]
    public void TearDown() => _folder.Dispose();

    [Test]
    public void AProjectNotYetNoted_IsAskedForNoLessons() =>
        Assert.That(Opened().AsksFor(OneProject, APiece), Is.False);

    [Test]
    public void APieceDoneAtTheFirstReading_IsNeverAskedForLessons()
    {
        DoneBeforeLessons done = Opened();
        done.Note(Board(done, objectiveDone: true).All);
        done.Note(Board(done, objectiveDone: false).All);

        Assert.That(done.AsksFor(OneProject, APiece), Is.False);
    }

    [Test]
    public void APieceDoneLater_IsAskedForLessons()
    {
        DoneBeforeLessons done = Opened();
        done.Note(Board(done, objectiveDone: false).All);
        PieceOfWork piece = Board(done, objectiveDone: true).All.Single().Pieces.Single();

        Assert.That((done.AsksFor(OneProject, APiece), piece.Status.State), Is.EqualTo((true, StageNodeState.LessonsOwed)));
    }

    [Test]
    public void AnAcceptedPiece_WhoseSessionIsWorkingAtTheFirstReading_IsNeverAskedForLessons()
    {
        DoneBeforeLessons done = Opened();
        done.Note(Board(done, objectiveDone: true, SessionLifecycle.Running).All);

        Assert.That(done.AsksFor(OneProject, APiece), Is.False);
    }

    [Test]
    public void WhatWasNoted_IsKeptForTheNextRun()
    {
        DoneBeforeLessons first = Opened();
        first.Note(Board(first, objectiveDone: true).All);
        first.Document.Flush();
        DoneBeforeLessons next = Opened();

        Assert.That((next.AsksFor(OneProject, APiece), next.AsksFor(OneProject, "a-later-piece")), Is.EqualTo((false, true)));
    }

    [Test]
    public void BeforeItsFileIsRead_NothingIsAskedFor_AndNothingIsNoted()
    {
        DoneBeforeLessons unread = new(File);
        unread.Note(Board(unread, objectiveDone: false).All);
        unread.Read();

        Assert.That(unread.AsksFor(OneProject, APiece), Is.False);
    }

    [Test]
    public void AFileThatCannotBeRead_AsksForNothing_AndIsLeftAsItIs()
    {
        System.IO.File.WriteAllText(File, "{ not json");
        DoneBeforeLessons done = Opened();
        done.Note(Board(done, objectiveDone: false).All);
        done.Document.Flush();

        Assert.That((done.AsksFor(OneProject, APiece), System.IO.File.ReadAllText(File)), Is.EqualTo((false, "{ not json")));
    }

    private DoneBeforeLessons Opened()
    {
        DoneBeforeLessons done = new(File);
        done.Read();

        return done;
    }

    private ProjectSet Board(DoneBeforeLessons done, bool objectiveDone, SessionLifecycle lifecycle = SessionLifecycle.NotStarted)
    {
        ProjectFileReading reading = WriteOne(_folder, "feature", Files("plan.md"), objectiveDone: objectiveDone);

        return new ProjectSet([reading], ProjectMembers.From([reading]),
            new ProjectBoardFacts([], [], [Card(ACard, lifecycle)], Array.Empty<Link>(), StageReports.None) { AsksForLessons = done.AsksFor });
    }
}
