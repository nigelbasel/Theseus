using Theseus.App.ViewModels;
using Theseus.Model.Projects;

namespace Theseus.Tests.ViewModels;

[TestFixture]
public class ObjectiveOptionTests
{
    private static readonly IReadOnlyList<ObjectiveOption> Plan =
    [
        new("1.1", "The board and its cards", PlanState.Done),
        new("2.1", "Someday", PlanState.Later),
        new("3.1", "Memory in use", PlanState.Next),
        new("4.2", "Objectives are numbered", PlanState.UnderWay),
        new("4.27", "Defects found in use", PlanState.UnderWay),
        new("5.1", "No state written"),
    ];

    [Test]
    public void UnderWayComesFirst_ThenNext_AndDoneIsLeftOut() =>
        Assert.That(Numbers(string.Empty, showDone: false), Is.EqualTo(new[] { "4.2", "4.27", "3.1", "2.1", "5.1" }));

    [Test]
    public void DoneIsShownWhenAsked_Last() =>
        Assert.That(Numbers(string.Empty, showDone: true)[^1], Is.EqualTo("1.1"));

    [TestCase("4.27", new[] { "4.27" })]
    [TestCase("4.2", new[] { "4.2", "4.27" })]
    [TestCase("use found", new[] { "4.27" })]
    [TestCase("IN USE", new[] { "4.27", "3.1" })]
    [TestCase("nothing like it", new string[0])]
    public void TheSearch_FindsByNumberOrWords(string search, string[] found) =>
        Assert.That(Numbers(search, showDone: false), Is.EqualTo(found));

    private static string[] Numbers(string search, bool showDone) =>
        [.. new ProjectOption("p", "P", Plan).Matching(search, showDone).Select(objective => objective.Number)];
}
