using Theseus.Model.Projects;

namespace Theseus.Tests.Projects;

/// <summary>Notes on a document's passages: kept until their version is replaced, sent with it, and shown on the next.</summary>
[TestFixture]
public class PassageNoteBookTests
{
    private static readonly PassageNote Note = new("It retries three times.", "How it works", "Why three?\nSay so.");
    private string _file = string.Empty;

    [SetUp]
    public void SetUp() => _file = Path.Combine(Directory.CreateTempSubdirectory("notes").FullName, "notes.json");

    [TearDown]
    public void TearDown() => Directory.Delete(Path.GetDirectoryName(_file)!, recursive: true);

    [Test]
    public void NotesNotSent_AreKeptAcrossARestart_UntilTheirVersionIsReplaced()
    {
        new PassageNoteBook(_file).Keep("lk-1", "v1", [Note]);
        PassageNoteBook again = new(_file);

        Assert.That(again.Unsent("lk-1", "v1"), Is.EqualTo(new[] { Note }));
        Assert.That(again.Unsent("lk-1", "v2"), Is.Empty);
        Assert.That(again.SentOnEarlier("lk-1", "v2"), Is.Empty, "they were never sent");
    }

    [Test]
    public void NotesSent_AreShownOnTheNextVersion_NotOnTheirOwn()
    {
        PassageNoteBook book = new(_file);
        book.Keep("lk-1", "v1", [Note]);

        book.Sent("lk-1", "v1", [Note]);

        Assert.That(book.Unsent("lk-1", "v1"), Is.Empty);
        Assert.That(book.SentOnEarlier("lk-1", "v1"), Is.Empty);
        Assert.That(new PassageNoteBook(_file).SentOnEarlier("lk-1", "v2"), Is.EqualTo(new[] { Note }));
    }

    [Test]
    public void NotesMadeOnTheNextVersion_DoNotHideThoseItWasSentBackWith()
    {
        PassageNoteBook book = new(_file);
        book.Sent("lk-1", "v1", [Note]);

        book.Keep("lk-1", "v2", [Note with { Text = "Still not said." }]);

        Assert.That(book.SentOnEarlier("lk-1", "v2"), Is.EqualTo(new[] { Note }));
    }

    [Test]
    public void AcceptingTheDocument_ClosesItsNotes()
    {
        PassageNoteBook book = new(_file);
        book.Sent("lk-1", "v1", [Note]);

        book.Accepted("lk-1");

        Assert.That(new PassageNoteBook(_file).SentOnEarlier("lk-1", "v2"), Is.Empty);
    }

    [Test]
    public void TheReason_IsWhatWasTyped_ThenEachNoteUnderItsPassage()
    {
        SendBackReason reason = new("  Two things.\n", [Note, new PassageNote("one\ntwo", string.Empty, "Merge them.")]);

        Assert.That(reason.Text.ReplaceLineEndings("\n"),
            Is.EqualTo("  Two things.\n\n\n> It retries three times.\n\nWhy three?\nSay so.\n\n> one\n> two\n\nMerge them."));
    }

    [Test]
    public void NotesAlone_AreEnoughToSendBack()
    {
        Assert.That(new SendBackReason(" ", [Note]).IsEmpty, Is.False);
        Assert.That(new SendBackReason(" ", []).IsEmpty, Is.True);
    }
}
