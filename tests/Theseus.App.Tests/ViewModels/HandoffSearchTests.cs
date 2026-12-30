using Theseus.App.ViewModels;

namespace Theseus.Tests.ViewModels;

/// <summary>Only a refresh's background reading searches a card's folders for its handover notes.</summary>
[TestFixture]
public class HandoffSearchTests
{
    private ShellFixture _fixture = null!;
    private string _folder = null!;

    private WorkstreamCardViewModel Card(string key) => _fixture.Shell.Board.Card(key)!;

    [SetUp]
    public void SetUp()
    {
        _fixture = new ShellFixture(new DateTimeOffset(2026, 12, 30, 9, 0, 0, TimeSpan.Zero));
        _folder = _fixture.Card("forms");
        _fixture.Card("spike");
        _fixture.Shell.Reconcile.Run();
        File.WriteAllText(Path.Combine(_folder, "SESSION-STATUS-forms.md"), "Written since the refresh.");
    }

    [TearDown]
    public void TearDown() => _fixture.Dispose();

    [Test]
    public void ACardChangedSinceTheRefresh_IsNotSearchedForAgain_UntilTheNext()
    {
        Card("forms").Workstream = Card("forms").Workstream with { IsBlocked = true };

        _fixture.Shell.SyncLifecycles();
        string before = Card("forms").HandoffRenameTo;
        _fixture.Shell.Reconcile.Run();

        Assert.That((before, Path.GetFileName(Card("forms").HandoffRenameTo)), Is.EqualTo((string.Empty, "HANDOFF-card-forms.md")));
    }

    [Test]
    public void ACardNotSearchedForYet_StillWarnsOfAJiraIssueItShares()
    {
        Card("forms").Workstream = Card("forms").Workstream with { JiraKeys = ["ABC-1"], Title = "Renamed" };
        Card("spike").Workstream = Card("spike").Workstream with { JiraKeys = ["ABC-1"] };

        _fixture.Shell.SyncLifecycles();

        Assert.That(new[] { Card("forms").Clash, Card("spike").Clash }, Has.All.Contain("ABC-1"));
    }
}
