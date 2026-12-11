using Theseus.Model.Locks;
using Theseus.Model.Projects;
using Theseus.Model.Stopping;

namespace Theseus.Tests.Stopping;

/// <summary>What is left for a session's next turn is joined to what already waits, losing neither.</summary>
[TestFixture]
public class NextTurnTellsTests
{
    private const string Session = "0b6f4d3c-2a1e-4c55-9d7a-6f1e2b3c4d5e";
    private static readonly DateTimeOffset Nine = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset GrantLapses = Nine + LockBook.ToldReservation;
    private static readonly DateTimeOffset BoardTellLapses = Nine + AcceptedTell.Waits;
    private static readonly string Break = Environment.NewLine + Environment.NewLine;
    private string _folder = string.Empty;
    private StopRequestStore _waiting = null!;
    private NextTurnTells _tells = null!;

    [SetUp]
    public void MakeFolder()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"theseus-next-turn-{Guid.NewGuid():N}");
        _waiting = new StopRequestStore(_folder);
        _tells = new NextTurnTells(_waiting);
    }

    [TearDown]
    public void RemoveFolder()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public void AGrantJoinedToALongerLivedTell_DoesNotShortenItsLife()
    {
        Queue("the spec was accepted", Nine, BoardTellLapses);

        Assert.That(Queue("a lock was granted", Nine, GrantLapses), Is.True);

        PendingStopRequest joined = _waiting.Waiting(Session)!;
        Assert.That(joined.Text, Is.EqualTo($"the spec was accepted{Break}a lock was granted"));
        Assert.That(joined.ExpiresUtc, Is.EqualTo(BoardTellLapses));
    }

    [Test]
    public void ALongerLivedTellJoinedToAGrant_WaitsItsOwnLife()
    {
        Queue("a lock was granted", Nine, GrantLapses);

        Queue("the spec was accepted", Nine, BoardTellLapses);

        Assert.That(_waiting.Waiting(Session)!.ExpiresUtc, Is.EqualTo(BoardTellLapses));
    }

    [Test]
    public void ATellThatHasLapsed_IsNotBroughtBackByALaterOne()
    {
        Queue("a lock was granted", Nine, GrantLapses);

        Queue("the spec was accepted", GrantLapses, BoardTellLapses);

        Assert.That(_waiting.Waiting(Session)!.Text, Is.EqualTo("the spec was accepted"));
    }

    [Test]
    public void TextsLeftAtOnce_AreAllKept()
    {
        string[] texts = [.. Enumerable.Range(1, 40).Select(number => $"grant {number}.")];
        bool[] left = new bool[texts.Length];

        Parallel.For(0, texts.Length, index => left[index] =
            new NextTurnTells(new StopRequestStore(_folder)).Queue("card", "Card", Session, texts[index], Nine, GrantLapses));

        Assert.That(left, Is.All.True);
        Assert.That(_waiting.Waiting(Session)!.Text.Split(Break), Is.EquivalentTo(texts));
    }

    [Test]
    public void AFailedWriteOverAWaitingTell_IsNotReportedAsLeft()
    {
        Queue("the spec was accepted", Nine, BoardTellLapses);
        string path = StopRequestPath.For(_folder, Session)!;

        using (FileStream reading = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.That(Queue("a lock was granted", Nine, GrantLapses), Is.False);
        }

        Assert.That(_waiting.Waiting(Session)!.Text, Is.EqualTo("the spec was accepted"));
    }

    [Test]
    public void AGrantsText_SaysWhenItLapses_SinceItMayWaitLongerThanThat()
    {
        LockGrantNotice grant = new("token-1", "card", Session, LockNames.Tests, "a suite", null, Nine, GrantLapses);

        Assert.That(grant.Text, Does.Contain("until 10 Dec 09:10 UTC").And.Contain("ignore this if that time is past"));
    }

    private bool Queue(string text, DateTimeOffset now, DateTimeOffset expires) =>
        _tells.Queue("card", "Card", Session, text, now, expires);
}
