using Theseus.App.ViewModels;
using Theseus.Model.Board;
using Theseus.Tests.Projects;

namespace Theseus.Tests.ViewModels;

/// <summary>
/// A board search carried into a project view (card-search-and-tags item 7): the matching pieces are highlighted with the
/// view's own highlight, which hovering an objective does not wipe, and clearing the search clears it.
/// </summary>
[TestFixture]
public class ProjectViewSearchTests
{
    private TestProjectsFolder _folder = null!;

    [SetUp]
    public void SetUp() => _folder = TestProjectsFolder.Create();

    [TearDown]
    public void TearDown() => _folder.Dispose();

    [Test]
    public void TheMatchingPieces_AreHighlighted_AndOnlyThey()
    {
        ProjectViewModel view = new ProjectViews(_folder).Theseus();
        PieceNodeViewModel target = view.AllNodes.First();

        view.ShowSearch(node => node == target);

        Assert.Multiple(() =>
        {
            Assert.That(target.IsHighlighted, Is.True);
            Assert.That(view.AllNodes.Where(node => node != target).Any(node => node.IsHighlighted), Is.False);
            Assert.That(view.SearchHits, Is.EqualTo(new[] { target }));
        });
    }

    [Test]
    public void HoveringAnObjective_KeepsTheSearchsHighlight()
    {
        ProjectViewModel view = new ProjectViews(_folder).Theseus();
        PieceNodeViewModel target = view.AllNodes.First();
        view.ShowSearch(node => node == target);

        view.HighlightObjective("no-such-objective");
        view.HighlightObjective(null);

        Assert.That(target.IsHighlighted, Is.True);
    }

    [Test]
    public void OpeningWithASearch_OpensWhatHidesTheMatches()
    {
        ProjectViewModel view = new ProjectViews(_folder).Theseus();
        view.CollapseAllCommand.Execute(null);
        PieceNodeViewModel target = view.AllNodes.Last();
        view.ShowSearch(node => node == target);

        view.RevealSearch();

        Assert.Multiple(() =>
        {
            Assert.That(view.Rounds.Where(round => round.Boxes.Contains(target)).All(round => round.IsOpen), Is.True);
            Assert.That(view.AllObjectives.Where(heading => heading.Pieces.Contains(target)).All(heading => heading.IsOpen), Is.True);
        });
    }

    [TestCase("privacy-site")]
    [TestCase("consent-banner")]
    public void ABox_IsFoundByItsCardsRepoAndBranch(string typed)
    {
        ProjectViewModel view = new ProjectViews(_folder).Theseus();
        PieceNodeViewModel target = view.AllNodes.First(node => node.Piece.Card is not null);
        FilterableCard card = new(new SearchableCard(target.Piece.Card!.Key, "", "", "", [], [], ["owner/consent-banner"], ["privacy-site"]),
            IsLive: false, WaitsOnOwner: false, SinceLastSession: null);
        SearchCarry carry = new(CardFilter.None with { Query = SearchQuery.Parse(typed) }, key => key == card.Text.Key ? card : null);

        view.ShowSearch(carry.Highlights);

        Assert.That(view.SearchHits, Does.Contain(target).And.All.Matches<PieceNodeViewModel>(node => node.Piece.Card?.Key == card.Text.Key
            || node.Piece.CheckCards.Any(check => check.Key == card.Text.Key)));
    }

    [Test]
    public void ClearingTheSearch_ClearsTheHighlight()
    {
        ProjectViewModel view = new ProjectViews(_folder).Theseus();
        view.ShowSearch(_ => true);

        view.ShowSearch(null);

        Assert.That(view.AllNodes.Any(node => node.IsHighlighted), Is.False);
    }

    [Test]
    public void WhatTheFilterHides_Goes_WithTheHeadingsLeftEmpty_AndComesBack()
    {
        ProjectViewModel view = new ProjectViews(_folder).Theseus();
        PieceNodeViewModel target = view.AllNodes.First();

        view.ShowSearch(null, hides: node => node != target);

        Assert.Multiple(() =>
        {
            Assert.That(view.AllNodes.Where(node => node.IsShown), Is.EqualTo(new[] { target }));
            Assert.That(view.AllObjectives.Where(heading => heading.IsShown), Has.All.Matches<ObjectiveHeadingViewModel>(heading => heading.Pieces.Contains(target)));
            Assert.That(view.HiddenText, Does.EndWith("pieces hidden"));
        });

        view.ShowSearch(null);

        Assert.Multiple(() =>
        {
            Assert.That(view.AllNodes.Select(node => node.IsShown), Is.All.True);
            Assert.That(view.AllObjectives.Select(heading => heading.IsShown), Is.All.True);
            Assert.That(view.HiddenText, Is.Empty);
        });
    }
}
