using Theseus.Model.Board;

namespace Theseus.Tests.Board;

[TestFixture]
public class CardFilterShowingTests
{
    private static readonly WorkedOn LastWeek = WorkedOn.Choices.Single(choice => choice.Label == "Last week");

    private static CardFilter Typed(string text) => CardFilter.None with { Query = SearchQuery.Parse(text) };

    private static FilterableCard Card(string title, string[]? tags = null, bool live = false, bool waits = false, double? daysAgo = null) =>
        new(new SearchableCard(title, title, "", "", [], tags ?? [], [], []), live, waits, daysAgo is { } days ? TimeSpan.FromDays(days) : null);

    [Test]
    public void ACardThatDoesNotMatch_IsDimmed_AndHiddenWithHideTheRest()
    {
        CardFilter filter = Typed("alpha");

        Assert.Multiple(() =>
        {
            Assert.That(filter.Showing(Card("alpha")), Is.EqualTo(CardShowing.Shown));
            Assert.That(filter.Showing(Card("beta")), Is.EqualTo(CardShowing.Dimmed));
            Assert.That((filter with { HideRest = true }).Showing(Card("beta")), Is.EqualTo(CardShowing.Hidden));
        });
    }

    [Test]
    public void HideTheRest_WithNothingToMatch_HidesNothing()
    {
        CardFilter filter = CardFilter.None with { HideRest = true };

        Assert.Multiple(() =>
        {
            Assert.That(filter.Showing(Card("beta")), Is.EqualTo(CardShowing.Shown));
            Assert.That(filter.HidesEmptyPlaces, Is.False);
        });
    }

    [TestCase(false, false, CardShowing.Hidden)]
    [TestCase(true, false, CardShowing.Shown)]
    [TestCase(false, true, CardShowing.Shown)]
    public void ActiveOnly_HidesACardWithNoSessionAndNothingWaiting(bool live, bool waits, CardShowing expected) =>
        Assert.That((CardFilter.None with { ActiveOnly = true }).Showing(Card("a", live: live, waits: waits)), Is.EqualTo(expected));

    [TestCase(6.9, true)]
    [TestCase(7.1, false)]
    [TestCase(null, false)]
    public void WorkedOnInTheLastWeek_MatchesACardWithASessionOpenWithinIt(double? daysAgo, bool expected) =>
        Assert.That((CardFilter.None with { WorkedOn = LastWeek }).Admits(Card("a", daysAgo: daysAgo)), Is.EqualTo(expected));

    [Test]
    public void ACardWithASessionOpenNow_IsWorkedOn_HoweverLongAgoItsLastRunEnded() =>
        Assert.That((CardFilter.None with { WorkedOn = LastWeek }).Admits(Card("a", live: true, daysAgo: 90)), Is.True);

    [Test]
    public void EveryPart_MustMatch()
    {
        CardFilter filter = Typed("alpha #blue") with { WorkedOn = LastWeek };

        Assert.Multiple(() =>
        {
            Assert.That(filter.Admits(Card("alpha", ["blue"], daysAgo: 1)), Is.True);
            Assert.That(filter.Admits(Card("alpha", ["blue"], daysAgo: 30)), Is.False);
            Assert.That(filter.Admits(Card("alpha", daysAgo: 1)), Is.False);
            Assert.That(filter.Admits(Card("beta", ["blue"], daysAgo: 1)), Is.False);
        });
    }

    [Test]
    public void AProject_MatchesByItsOwnCard_OrByAnyCardInIt()
    {
        FilterableProject project = new(Card("Site"), [Card("alpha"), Card("beta")]);

        Assert.Multiple(() =>
        {
            Assert.That(Typed("site").Admits(project), Is.True);
            Assert.That(Typed("beta").Admits(project), Is.True);
            Assert.That(Typed("gamma").Admits(project), Is.False);
        });
    }

    [Test]
    public void AProject_IsWorkedOnAndActive_WhenAnyCardInItIs()
    {
        FilterableProject project = new(Card("Site"), [Card("alpha", live: true), Card("beta")]);

        Assert.Multiple(() =>
        {
            Assert.That((Typed("site") with { WorkedOn = LastWeek }).Admits(project), Is.True);
            Assert.That((CardFilter.None with { ActiveOnly = true }).Showing(project), Is.EqualTo(CardShowing.Shown));
        });
    }

    [Test]
    public void ATab_FollowsTheTagsOnTheProjectsOwnCard_NotThoseOfTheCardsInIt()
    {
        CardFilter filter = CardFilter.None with { TickedTags = ["blue"] };

        Assert.Multiple(() =>
        {
            Assert.That(filter.ShowingTab(new FilterableProject(Card("Site", ["blue"]), []), isOpen: false), Is.EqualTo(CardShowing.Shown));
            Assert.That(filter.ShowingTab(new FilterableProject(Card("Site"), [Card("alpha", ["blue"])]), isOpen: false), Is.EqualTo(CardShowing.Dimmed));
        });
    }

    [Test]
    public void ATab_IsFoundByAWordOnACardInItsProject() =>
        Assert.That((Typed("alpha") with { HideRest = true }).ShowingTab(new FilterableProject(Card("Site"), [Card("alpha")]), isOpen: false),
            Is.EqualTo(CardShowing.Shown));

    [Test]
    public void TheOpenTab_IsNeverHidden()
    {
        FilterableProject quiet = new(Card("Site"), []);
        CardFilter filter = CardFilter.None with { ActiveOnly = true };

        Assert.Multiple(() =>
        {
            Assert.That(filter.ShowingTab(quiet, isOpen: false), Is.EqualTo(CardShowing.Hidden));
            Assert.That(filter.ShowingTab(quiet, isOpen: true), Is.EqualTo(CardShowing.Dimmed));
        });
    }

    [Test]
    public void TwoFiltersThatAskTheSame_AreEqual()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Typed("alpha  beta"), Is.EqualTo(Typed("alpha beta ")));
            Assert.That(Typed("alpha"), Is.Not.EqualTo(Typed("alpha") with { HideRest = true }));
            Assert.That(CardFilter.None, Is.Not.EqualTo(CardFilter.None with { WorkedOn = LastWeek }));
        });
    }

    [Test]
    public void TheTitleLine_SaysWorkedOn() =>
        Assert.That((CardFilter.None with { WorkedOn = LastWeek }).Describe(2, 9), Is.EqualTo("Filtered: worked on in the last week · 2 of 9"));
}
