using Theseus.App.ViewModels;
using Theseus.Model.Abstractions;
using Theseus.Model.Links;

namespace Theseus.Tests.ViewModels;

[TestFixture]
public class ChainsFollowTheBoardFilterTests
{
    private static readonly DateTimeOffset Nine = new(2026, 12, 28, 9, 0, 0, TimeSpan.Zero);

    private string _directory = string.Empty;
    private BoardFixture _fixture = null!;
    private ChainsViewModel _chains = null!;

    [SetUp]
    public void SetUp()
    {
        _directory = Path.Combine(Path.GetTempPath(), $"theseus-chains-board-{Guid.NewGuid():N}");
        LinkBook book = new LinkBook(new LinkStateStore(Path.Combine(_directory, "links.json")), new FixedClock(Nine));
        _fixture = new BoardFixture().With("lead").With("research").With("build").With("old-lead").With("old-child");
        _fixture.Board.Refresh();
        InProject("lead", "theseus");
        InProject("research", "theseus");
        InProject("build", "theseus");
        InProject("old-lead", "bym");
        InProject("old-child", "bym");
        book.Add(LinkKind.HandsOver, "lead", "research");
        book.Add(LinkKind.HandsOver, "research", "build");
        book.Add(LinkKind.HandsOver, "old-lead", "old-child");
        _chains = new ChainsViewModel(book, () => [.. _fixture.Board.Cards], () => "briefs", () => { }, _ => { });
        _chains.FollowBoard(_fixture.Board);
        _chains.Update();
        _chains.ClearFiltersCommand.Execute(null);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Test]
    public void ABoardFilter_ListsOnlyTheMatchingChain_AndHidesTheProjectsAndWorkstreamsThatDoNotMatch()
    {
        _fixture.Board.Search.Text = "build";

        Assert.Multiple(() =>
        {
            Assert.That(Group("bym").IsShown, Is.False);
            Assert.That(Group("theseus").IsShown, Is.True);
            Assert.That(Row("build").IsShown, Is.True);
            Assert.That(Row("lead").IsContext, Is.True, "the card above the match stays, to show where it sits");
            Assert.That(Row("old-lead").IsShown, Is.False);
            Assert.That(Row("old-child").IsShown, Is.False);
            Assert.That(_chains.HiddenSummary, Does.Contain("by the board's filter"));
        });
    }

    [Test]
    public void ClearingTheBoardFilter_ShowsEveryChainAgain()
    {
        _fixture.Board.Search.Text = "build";
        _fixture.Board.Search.Clear();

        Assert.Multiple(() =>
        {
            Assert.That(Rows(_chains.Roots).Where(row => !row.IsGroup).Select(row => row.IsShown), Is.All.True);
            Assert.That(Group("bym").IsShown, Is.True);
            Assert.That(_chains.HiddenSummary, Does.Not.Contain("board"));
        });
    }

    [Test]
    public void ActiveOnlyOnTheBoard_HidesEveryChainWithNothingActive()
    {
        _fixture.Board.Search.ActiveOnly = true;

        Assert.Multiple(() =>
        {
            Assert.That(Rows(_chains.Roots).Where(row => !row.IsGroup).Select(row => row.IsShown), Is.All.False);
            Assert.That(_chains.AllHiddenText, Is.EqualTo("Every chain is hidden by the board's filter: clear it on the board to see them"));
            Assert.That(_chains.CanClearWhatHides, Is.False, "Clear filters clears only the panel's own, so it is not offered");
        });
    }

    [Test]
    public void ShowingTheArchive_DropsActiveOnly_ForChainsAsForTheBoard()
    {
        BoardFixture fixture = new BoardFixture().With("old-lead").With("old-child").Archive("old-lead").Archive("old-child");
        fixture.Board.Refresh();
        LinkBook book = new LinkBook(new LinkStateStore(Path.Combine(_directory, "archive-links.json")), new FixedClock(Nine));
        book.Add(LinkKind.HandsOver, "old-lead", "old-child");
        ChainsViewModel chains = new ChainsViewModel(book, () => [.. fixture.Board.Cards], () => "briefs", () => { }, _ => { });
        chains.FollowBoard(fixture.Board);
        chains.ClearFiltersCommand.Execute(null);
        fixture.Board.Search.ActiveOnly = true;

        fixture.Board.ShowArchived = true;
        chains.Update();

        Assert.That(Rows(chains.Roots).Select(row => row.IsShown), Is.Not.Empty.And.All.True);
    }

    [Test]
    public void TheReadyList_FollowsTheBoardsFilterToo()
    {
        _fixture.Board.Search.Text = "build";

        Assert.That(_chains.ShownReady.Select(node => node.Key), Has.None.EqualTo("old-lead").And.None.EqualTo("lead"));
    }

    private void InProject(string key, string project)
    {
        WorkstreamCardViewModel card = _fixture.Card(key)!;
        card.Workstream = card.Workstream with { Project = project };
    }

    private ChainNodeViewModel Group(string project) => _chains.Roots.Single(row => row.Key == "project:" + project);

    private ChainNodeViewModel Row(string key) => Rows(_chains.Roots).Single(row => row.Key == key);

    private static IEnumerable<ChainNodeViewModel> Rows(IEnumerable<ChainNodeViewModel> nodes) =>
        nodes.SelectMany(node => new[] { node }.Concat(Rows(node.Children)));

    private sealed class FixedClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow => now;
    }
}
