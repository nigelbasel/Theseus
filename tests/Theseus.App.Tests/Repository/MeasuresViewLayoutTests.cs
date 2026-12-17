using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Theseus.App.ViewModels;
using Theseus.App.Views;
using Theseus.Model.Projects;
using Theseus.Tests.Accessibility;
using Theseus.Tests.Projects;
using Theseus.Tests.ViewModels;

namespace Theseus.Tests.Repository;

/// <summary>The Measures tab laid out as WPF lays it out: in place of the work, with a row for each step.</summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
public class MeasuresViewLayoutTests
{
    private static readonly DateTimeOffset Friday = new(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);

    private static Visibility Shown(FrameworkElement element) => ((FrameworkElement)element.Parent).Visibility;

    private static T LaidOut<T>(T control, double height = 900) where T : FrameworkElement
    {
        control.Width = 1400;
        control.Height = height;
        control.Measure(new Size(1400, height));
        control.Arrange(new Rect(0, 0, 1400, height));
        control.UpdateLayout();

        return control;
    }

    private static MeasuresViewModel Measures(int steps)
    {
        MeasuresViewModel measures = new("theseus");
        CheckPass pass = new(1, new ReviewHalf("r", "abc", [], [], "", Friday), new TestsHalf("t", "abc", 10, 0, "", [], Friday));
        List<PieceOfWork> pieces = [.. Enumerable.Range(1, steps).Select(number =>
            new PieceOfWork($"step-{number}", $"card-{number}", $"card-{number}", "1.1", "An objective", PipelineKind.Feature, null, false, [])
            {
                Title = $"Step {number}",
                Checks = new CheckHistory([pass]),
            })];

        // A WPF control gives its thread a synchronization context, which a wait on that thread would starve.
        SynchronizationContext.SetSynchronizationContext(null);
        measures.ReadAsync(pieces, () => []).GetAwaiter().GetResult();

        return measures;
    }

    [Test]
    public void ChoosingMeasures_ShowsTheTab_InPlaceOfTheWorkAndItsToolbar()
    {
        using TestProjectsFolder folder = TestProjectsFolder.Create();
        ProjectViewModel view = new ProjectViews(folder).Theseus();
        ProjectView control = LaidOut(new ProjectView { DataContext = view });
        FrameworkElement work = (FrameworkElement)control.FindName("Split");
        FrameworkElement tab = (FrameworkElement)control.FindName("MeasuresTab");

        Assert.That((work.Visibility, Shown(tab)), Is.EqualTo((Visibility.Visible, Visibility.Collapsed)));

        view.IsMeasures = true;
        LaidOut(control);

        Assert.That((work.Visibility, Shown(tab)), Is.EqualTo((Visibility.Collapsed, Visibility.Visible)));
        Assert.That(Shown((FrameworkElement)control.FindName("Toolbar")), Is.EqualTo(Visibility.Collapsed));
    }

    [Test]
    public void AVisitToMeasures_LeavesTheWorkScrolledWhereItWas()
    {
        using TestProjectsFolder folder = TestProjectsFolder.Create();
        ProjectViewModel view = new ProjectViews(folder).Theseus();
        view.ExpandAllCommand.Execute(null);
        ProjectView control = LaidOut(new ProjectView { DataContext = view }, height: 300);
        ScrollViewer flow = (ScrollViewer)control.FindName("Flow");
        flow.ScrollToVerticalOffset(120);
        LaidOut(control, height: 300);
        double before = flow.VerticalOffset;
        bool byFlow = view.IsGroupedByFlow;

        view.IsMeasures = true;
        LaidOut(control, height: 300);
        view.IsGroupedByFlow = byFlow;
        view.IsGroupedByObjectives = !byFlow;
        LaidOut(control, height: 300);

        Assert.That(before, Is.GreaterThan(0), "the work can be scrolled at this height");
        Assert.That(flow.VerticalOffset, Is.EqualTo(before));
    }

    [Test]
    public void ManySteps_ScrollInsideTheTab_RatherThanRunOffIt()
    {
        MeasuresView control = LaidOut(new MeasuresView { DataContext = Measures(steps: 100) });
        ListView steps = (ListView)control.FindName("StepList");

        Assert.That(steps.Items, Has.Count.EqualTo(100));
        Assert.That(steps.TranslatePoint(new Point(0, steps.ActualHeight), control).Y, Is.LessThanOrEqualTo(900));
    }

    [Test]
    public void ARow_IsReadOutWithItsFigures()
    {
        MeasuresView control = LaidOut(new MeasuresView { DataContext = Measures(steps: 1) });
        ListView steps = (ListView)control.FindName("StepList");
        ListViewItem row = (ListViewItem)steps.ItemContainerGenerator.ContainerFromIndex(0);

        Assert.That(AutomationProperties.GetName(row),
            Is.EqualTo("1.1 Step 1: passes to come right 1, findings 0, failures in each pass 0, sent back 0"));
    }

    [Test]
    public void TheTab_AnnouncesNothingWrong()
    {
        Assert.That(AutomationTree.Problems(LaidOut(new MeasuresView { DataContext = Measures(steps: 3) })), Is.Empty);
    }
}
