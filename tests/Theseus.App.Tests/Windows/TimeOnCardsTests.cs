using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Theseus.App;
using Theseus.App.Services;
using Theseus.App.ViewModels;
using Theseus.App.Views;
using Theseus.Model.Projects;
using Theseus.Model.Reporting.Time;
using Theseus.Model.Settings;
using Theseus.Tests.Projects;
using Theseus.Tests.ViewModels;
using static Theseus.Tests.Projects.ProjectViewFixtures;
using static Theseus.Tests.Reporting.Time.TimeFixtures;

namespace Theseus.Tests.Windows;

/// <summary>Pictures are also written, in each theme, when <c>THESEUS_TIME_SHOTS</c> names a folder.</summary>
[TestFixture]
public sealed class TimeOnCardsTests
{
    private readonly (string Theme, AppTheme Colours, bool IsContrast)[] _themes =
        [("light", AppTheme.Light, false), ("dark", AppTheme.Dark, false), ("high-contrast", AppTheme.Light, true)];

    private readonly IReadOnlyList<PieceIdEntry> _pieces =
    [
        new("p1", BuildYourMarket, "bym-mcp-identity", ["bym-mcp-w1-identityserver-resources-and-staff-client"]),
        new("p2", BuildYourMarket, "bym-mcp-config", ["bym-mcp-w2-config-p5-refusal"]),
        new("p3", BuildYourMarket, "bym-mcp-host", ["bym-mcp-w4-mcp-host-and-staff-plugin"]),
    ];

    [Test]
    public void ACardOnTheBoard_ShowsItsTime_AndOneWithNoneShowsNoLine() => Over("board", (window, _, board) =>
    {
        TimeFigures figures = new() { AddUp = Totals };
        figures.ReadAsync().GetAwaiter().GetResult();
        figures.Show(board);
        Lay(window, 1400, 760);

        Assert.That(Shown(window, "CardTime"), Is.EqualTo(new[] { "You 1.2 h · Sessions 6.5 h" }));
    });

    [Test]
    public void AProjectsView_ShowsTimeOnItsBoxes_ItsHeadings_AndAtTheTop()
    {
        using TestProjectsFolder folder = TestProjectsFolder.Create();
        ProjectViews views = new(folder);

        Over("project", (_, _, _) =>
        {
            ProjectViewModel view = Built(folder, views);
            view.IsGroupedByObjectives = true;
            ProjectView control = new() { DataContext = view };
            control.SetResourceReference(System.Windows.Controls.Control.BackgroundProperty, "SolidBackgroundFillColorBaseBrush");
            Lay(control, 1100, 1200);

            Assert.Multiple(() =>
            {
                Assert.That(Shown(control, "ProjectTime"), Is.EqualTo(new[] { view.Time.Text }));
                Assert.That(Shown(control, "TimeOnNoPiece"), Is.EqualTo(new[] { "Not on any piece: " + view.TimeOnNoPiece.Text }));
                Assert.That(Shown(control, "PhaseTime"), Does.Contain(view.Phases[1].Time.Text));
                Assert.That(Shown(control, "ObjectiveTime"), Does.Contain(view.AllObjectives.Single(each => each.Objective?.Number == "1.2").Time.Text));
                Assert.That(Shown(control, "PieceTime"), Does.Contain(view.AllNodes.Single(node => node.Name == "bym-mcp-identity").Time.Text));
            });

            return control;
        });
    }

    [Test]
    public void AllProjects_ShowsTimeOnItsCards()
    {
        using TestProjectsFolder folder = TestProjectsFolder.Create();
        ProjectViews views = new(folder);

        Over("all-projects", (window, shell, _) =>
        {
            ProjectViewModel view = Built(folder, views);
            KanbanViewModel kanban = KanbanViewModel.Build([new KanbanProjectSource(BuildYourMarket, "Garden MCP", view)],
                views.Settings, _ => null, _ => { }, (_, _) => { });
            kanban.ShowsAll = true;
            shell.ShowAllProjects(kanban, [new ProjectTabViewModel(BuildYourMarket, "Garden MCP", false, null)]);
            Lay(window, 1600, 820);

            Assert.That(Shown(window, "CardTime"), Does.Contain(view.AllNodes.Single(node => node.Name == "bym-mcp-identity").Time.Text));
        });
    }

    private ProjectViewModel Built(TestProjectsFolder folder, ProjectViews views)
    {
        ProjectFileReading reading = WriteBuildYourMarket(folder);
        TimeTotals totals = Totals();

        return ProjectViewModel.Build(reading, PiecesOfWork.Build(reading, _ => null, BuildYourMarketBoard(), BuildYourMarketLinks()),
            LinksOn(BuildYourMarketLinks(), BuildYourMarketBoard()), [], views.Settings, views.Actions with { Times = () => totals });
    }

    private TimeTotals Totals() => new(Data(Facts(
        [
            Machine("cache", At(1), At(7, 30), project: null), Attended("cache", At(9), At(10, 12), project: null),
            Machine("one", At(2), At(9), project: BuildYourMarket) with { PieceId = "p1" },
            Attended("one", At(9), At(9, 30), project: BuildYourMarket) with { PieceId = "p1" },
            Machine("two", At(12), At(13, 12), project: BuildYourMarket) with { PieceId = "p2" },
            Machine("host", At(13), At(17), project: BuildYourMarket) with { PieceId = "p3" },
            Attended("project: " + BuildYourMarket, At(15), At(15, 18), project: BuildYourMarket),
        ])), _pieces);

    // Themes are switched for the pictures alone: switching them leaves App.xaml's styles unusable to the windows of later tests.
    private void Over(string picture, Func<MainWindow, FakeShell, BoardViewModel, FrameworkElement> test)
    {
        string? folder = Environment.GetEnvironmentVariable("THESEUS_TIME_SHOTS");
        Func<bool> original = ThemeApplier.IsHighContrast;

        MainWindowFixture.Run((window, shell) =>
        {
            if (!Directory.Exists(folder))
            {
                test(window, shell, shell.Board);

                return;
            }

            try
            {
                foreach ((string theme, AppTheme colours, bool isContrast) in _themes)
                {
                    ThemeApplier.IsHighContrast = () => isContrast;
                    ThemeApplier.Apply(colours);
                    Save(test(window, shell, shell.Board), Path.Combine(folder, $"{picture}-{theme}.png"));
                }
            }
            finally
            {
                ThemeApplier.IsHighContrast = original;
                ThemeApplier.Apply(AppTheme.Light);
            }
        }, board => board.With("cache", "In progress").With("quiet", "In progress"));
    }

    private void Over(string picture, Action<MainWindow, FakeShell, BoardViewModel> test) => Over(picture, (window, shell, board) =>
    {
        test(window, shell, board);

        return (FrameworkElement)window.Content;
    });

    private void Lay(FrameworkElement element, double width, double height)
    {
        FrameworkElement content = element is Window window ? (FrameworkElement)window.Content : element;
        content.Measure(new Size(width, height));
        content.Arrange(new Rect(0, 0, width, height));
        content.UpdateLayout();
    }

    private string[] Shown(FrameworkElement root, string name) =>
        [.. Texts(root is Window window ? (FrameworkElement)window.Content : root)
            .Where(text => text.Name == name && text.Visibility == Visibility.Visible && text.ActualWidth > 0).Select(text => text.Text)];

    private IEnumerable<TextBlock> Texts(DependencyObject root)
    {
        for (int index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, index);

            if (child is TextBlock text)
            {
                yield return text;
            }

            foreach (TextBlock below in Texts(child))
            {
                yield return below;
            }
        }
    }

    private void Save(FrameworkElement element, string path)
    {
        RenderTargetBitmap bitmap = new((int)element.ActualWidth, (int)element.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(element);
        PngBitmapEncoder png = new();
        png.Frames.Add(BitmapFrame.Create(bitmap));
        using FileStream file = File.Create(path);
        png.Save(file);
    }
}
