using System.Windows;
using System.Windows.Controls;
using Theseus.App;
using Theseus.App.ViewModels;
using Theseus.Model.Projects;

namespace Theseus.Tests.Windows;

[TestFixture]
[Apartment(ApartmentState.STA)]
public class AddToProjectWindowTests
{
    private AddToProjectWindow _window = null!;

    [SetUp]
    public void SetUp() => _window = new AddToProjectWindow([new ProjectOption("theseus", "Theseus",
        [new ObjectiveOption("1.1", "The board", PlanState.Done), new ObjectiveOption("4.27", "Defects found in use", PlanState.UnderWay), new ObjectiveOption("5.1", "Later on", PlanState.Later)])],
        "a-card");

    [TearDown]
    public void TearDown() => _window.Close();

    [Test]
    public void Typing_NarrowsTheList_AndChoosesTheFirstMatch()
    {
        Find<TextBox>("SearchBox").Text = "defects";

        Assert.That(Shown(), Is.EqualTo(new[] { "4.27" }));
        Assert.That(_window.Choice.Objective, Is.EqualTo("4.27"));
        Assert.That(Find<Button>("AddButton").IsEnabled, Is.True);
    }

    [Test]
    public void AChoiceTheSearchNoLongerMatches_IsDropped_SoAddCannotUseIt()
    {
        Find<TextBox>("SearchBox").Text = "defects";
        Find<TextBox>("SearchBox").Text = "no such objective";

        Assert.That(Find<Button>("AddButton").IsEnabled, Is.False);
    }

    [Test]
    public void DoneObjectives_AreHiddenUntilAsked()
    {
        Assert.That(Shown(), Is.EqualTo(new[] { "4.27", "5.1" }));

        Find<CheckBox>("ShowDoneBox").IsChecked = true;

        Assert.That(Shown(), Is.EqualTo(new[] { "4.27", "5.1", "1.1" }));
    }

    private string[] Shown() => [.. Find<ListBox>("ObjectiveBox").Items.Cast<ObjectiveOption>().Select(objective => objective.Number)];

    private T Find<T>(string name) where T : FrameworkElement => (T)_window.FindName(name);
}
