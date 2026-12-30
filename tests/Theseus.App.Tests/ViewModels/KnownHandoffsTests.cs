using Theseus.App.ViewModels;
using Theseus.Model.Domain;
using Theseus.Model.Sessions;

namespace Theseus.Tests.ViewModels;

/// <summary>The window's thread uses the handover notes a background reading found, and never searches for them itself.</summary>
[TestFixture]
public class KnownHandoffsTests
{
    private string _folder = null!;
    private ShellFixture _fixture = null!;
    private KnownHandoffs _known = null!;

    private WorkstreamCardViewModel Card => _fixture.Shell.Board.Card("forms")!;

    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(Path.GetTempPath(), "theseus-known-handoffs-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
        _fixture = new ShellFixture(new DateTimeOffset(2026, 12, 30, 9, 0, 0, TimeSpan.Zero));
        _fixture.Card("forms");
        _fixture.Shell.Reconcile.Run();
        Card.Workstream = Card.Workstream with { WorkingDirectory = _folder, StatusDocumentPath = null };
        _known = new KnownHandoffs();
        _known.Take(new LifecycleReading([("forms", Card.Workstream)], [], _ => string.Empty));
        File.WriteAllText(Path.Combine(_folder, "SESSION-STATUS-forms.md"), "Written since the search.");
    }

    [TearDown]
    public void TearDown()
    {
        _fixture.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Test]
    public void ACardWhoseSessionChanged_KeepsTheNotesFound_WithoutAnotherSearch()
    {
        Card.Workstream = Card.Workstream with { LastSessionId = "a-new-session", IsBlocked = true };

        Assert.That(_known.Of([Card])[Card], Is.EqualTo(Path.Combine(_folder, "HANDOFF-forms.md")));
    }

    [Test]
    public void ACardWhoseTitleChanged_WaitsForTheNextSearch()
    {
        Card.Workstream = Card.Workstream with { Title = "Contact forms" };

        Assert.That(_known.Of([Card]), Is.Empty);
    }

    [Test]
    public void ACardWhoseNotesWereChosen_NeedsNoSearch()
    {
        Card.Workstream = Card.Workstream with { StatusDocumentPath = @"C:\notes\chosen.md" };

        Assert.That(new KnownHandoffs().Of([Card])[Card], Is.EqualTo(@"C:\notes\chosen.md"));
    }

    [Test]
    public void ACardWithNoNotesKnown_IsStillToldToSessionsAsShown_WithItsNotesFoundThen()
    {
        BoardSnapshot told = new BoardSnapshotReading(new KnownHandoffs().OrEmpty([Card]),
            [Card.Workstream], _ => null, _ => null, _fixture.Clock.UtcNow).Read();

        Assert.That((told.Cards.Count, told.Card("forms")!.Handoff), Is.EqualTo((1, Path.Combine(_folder, "SESSION-STATUS-forms.md"))));
    }
}
