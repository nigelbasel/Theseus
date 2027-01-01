using Theseus.Model.Duties;
using Theseus.Model.Persistence;
using Theseus.Model.Projects;
using Theseus.Tests.Duties;

namespace Theseus.Tests.Persistence;

/// <summary>A book is read and changed at once while another thread's save of it waits for the disk.</summary>
[TestFixture]
public class BooksGiveWayWhileSavingTests
{
    private static readonly DateTimeOffset Nine = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan AtOnce = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan TimeLimit = TimeSpan.FromSeconds(20);

    private string _directory = null!;

    [SetUp]
    public void SetUp() => _directory = Directory.CreateTempSubdirectory("theseus-books-").FullName;

    [TearDown]
    public void TearDown() => Directory.Delete(_directory, recursive: true);

    [Test]
    public void TheDuties_AreReadAndChanged_WhileASessionsSaveIsHeldUp()
    {
        string file = Path.Combine(_directory, "duties.json");
        DutyBook book = new(new DutyStore(file), new DutyTestClock(Nine), TimeZoneInfo.Utc);
        string id = Set(book, "Check in").Id;

        AssertGivesWay(file, () => Set(book, "Tidy up"), book.Saves, () => book.Pause(id, Duty.Owner, null));

        Assert.That(new DutyBook(new DutyStore(file), new DutyTestClock(Nine), TimeZoneInfo.Utc).All.Select(duty => duty.IsPaused), Is.EqualTo(new[] { true, false }));
    }

    [Test]
    public void WhatWasSentBack_IsReadAndChanged_WhileAnothersSaveIsHeldUp()
    {
        string file = Path.Combine(_directory, "sent-back.json");
        string history = Path.Combine(_directory, "sent-back.history.jsonl");
        SentBackBook book = new(file, history);
        book.Add(Sent("first"));

        AssertGivesWay(file, () => book.Answered("first"), book.Saves, () => book.Add(Sent("second")));

        SentBackBook again = new(file, history);
        Assert.That((again.Of("first"), again.Of("second")?.CardKey), Is.EqualTo(((SentBack?)null, "second")));
    }

    [Test]
    public void TheNotes_AreReadAndChanged_WhileAnothersSaveIsHeldUp()
    {
        string file = Path.Combine(_directory, "passage-notes.json");
        PassageNoteBook book = new(file);
        book.Keep("one", "v1", [Note]);

        AssertGivesWay(file, () => book.Accepted("one"), book.Saves, () => book.Keep("two", "v1", [Note]));

        PassageNoteBook again = new(file);
        Assert.That((again.HasUnsent("one"), again.HasUnsent("two")), Is.EqualTo((false, true)));
    }

    private static PassageNote Note => new("a passage", "Tests", "Which?");

    private static SentBack Sent(string card) => new(card, "report", "It names no test.", Nine);

    private static Duty Set(DutyBook book, string name) =>
        book.Set("card", name, "Say how it went.", DutyCadence.Every(TimeSpan.FromHours(1)), DutyEnd.Never, null).Duty!;

    private static void AssertGivesWay(string file, Action others, SavesInTurn saves, Action windows)
    {
        Task held;

        using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            held = Task.Run(others);
            Thread.Sleep(100);
            saves.Later = _ => true;

            Assert.That(Task.Run(windows).Wait(AtOnce), Is.True, "the change did not wait for the other's save");
            Assert.That(held.IsCompleted, Is.False, "the other's save was still held up");
        }

        Assert.That(held.Wait(TimeLimit), Is.True);
        saves.Flush();
    }
}
