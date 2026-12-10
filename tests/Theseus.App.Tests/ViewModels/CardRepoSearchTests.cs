using Theseus.App.ViewModels;

namespace Theseus.Tests.ViewModels;

[TestFixture]
[Apartment(ApartmentState.STA)]
public sealed class CardRepoSearchTests
{
    private static readonly DateTimeOffset Nine = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    private ShellFixture _fixture = null!;

    [SetUp]
    public void SetUp() => _fixture = new ShellFixture(Nine);

    [TearDown]
    public void TearDown() => _fixture.Dispose();

    [TestCase("privacy-site")]
    [TestCase("consent-banner")]
    public void ACardWhoseRepoIsItsWorkingDirectory_IsFoundByTheReposNameAndBranch(string typed)
    {
        string work = _fixture.Card("gdpr");
        string repo = Path.Combine(work, "privacy-site");
        Directory.CreateDirectory(Path.Combine(repo, ".git"));
        Directory.CreateDirectory(Path.Combine(repo, "src"));
        File.WriteAllText(Path.Combine(repo, ".git", "HEAD"), "ref: refs/heads/owner/consent-banner\n");
        _fixture.Card("another");
        _fixture.Shell.Refresh();
        WorkstreamCardViewModel gdpr = _fixture.Shell.Board.Card("gdpr")!;
        gdpr.Workstream = gdpr.Workstream with { WorkingDirectory = Path.Combine(repo, "src") };
        _fixture.Shell.SyncPullRequests();

        _fixture.Shell.Board.Search.Text = typed;

        Assert.That(_fixture.Shell.Board.Matches.OfType<WorkstreamCardViewModel>().Select(card => card.Key), Is.EqualTo(new[] { "gdpr" }));
    }
}
