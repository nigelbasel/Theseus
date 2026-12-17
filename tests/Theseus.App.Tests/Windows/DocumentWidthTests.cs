using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using Theseus.App;
using Theseus.App.ViewModels;
using Theseus.Model.Projects;
using static Theseus.Tests.Windows.DialogHost;

namespace Theseus.Tests.Windows;

/// <summary>
/// The spec and report windows give their document the window's width, less a margin, rather than a reading column:
/// widened from 900 to 1900 pixels, the text runs on across the window.
/// </summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
public class DocumentWidthTests
{
    private static readonly string Text = "# A long spec\n\n" + string.Concat(Enumerable.Repeat("Every word of this paragraph runs on. ", 120));

    private string _folder = string.Empty;

    [SetUp]
    public void MakeFolder()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"theseus-width-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "spec.md"), Text);
    }

    [TearDown]
    public void RemoveFolder() => Directory.Delete(_folder, recursive: true);

    [Test]
    public void TheSpecWindow_WidenedFrom900To1900_GivesItsTextTheWidth()
    {
        Func<Window, FlowDocumentScrollViewer> viewer = window => ((SpecWindow)window).PreviewView;

        GrowsWithTheWindow(Column(Spec(), 900, viewer), Column(Spec(), 1900, viewer));
    }

    [Test]
    public void TheReportWindow_WidenedFrom900To1900_GivesItsTextTheWidth()
    {
        Func<Window, FlowDocumentScrollViewer> viewer = window => ((ReportWindow)window).ReportView;

        GrowsWithTheWindow(Column(Report(), 900, viewer), Column(Report(), 1900, viewer));
    }

    // A screen narrower than 1900 pixels keeps the window narrower, so the column is held to the width the window got.
    private static void GrowsWithTheWindow((double Window, double Column) narrow, (double Window, double Column) wide)
    {
        Assume.That(wide.Window - narrow.Window, Is.GreaterThan(200), "this screen cannot make the window much wider than 900 pixels");
        Assert.That(narrow.Column, Is.GreaterThan(700), "at 900 pixels the text is already wider than the old 640-pixel column");
        Assert.That(wide.Column - narrow.Column, Is.GreaterThan((wide.Window - narrow.Window) * 0.9),
            $"the column was {narrow.Column:0} pixels in a {narrow.Window:0}-pixel window and {wide.Column:0} in a {wide.Window:0}-pixel one");
    }

    // How wide the window is, and how wide the paragraph's text runs in it, at a width.
    private static (double Window, double Column) Column(Window window, double width, Func<Window, FlowDocumentScrollViewer> viewerOf)
    {
        window.Width = width;
        window.Height = 700;
        Open(window);

        try
        {
            Pump();
            Paragraph paragraph = viewerOf(window).Document.Blocks.OfType<Paragraph>().Last();
            List<Rect> characters = [];

            for (TextPointer? at = paragraph.ContentStart; at is not null && at.CompareTo(paragraph.ContentEnd) < 0;
                 at = at.GetNextInsertionPosition(LogicalDirection.Forward))
            {
                characters.Add(at.GetCharacterRect(LogicalDirection.Forward));
            }

            return (window.ActualWidth, characters.Max(rect => rect.Right) - characters.Min(rect => rect.Left));
        }
        finally
        {
            window.Close();
        }
    }

    private SpecWindow Spec() =>
        new(new SpecWindowViewModel(new SpecAtGate("theseus", "pr5", SpecIdentity.Hash(Text), Text, new WorkstreamSource(_folder)),
            shown => shown.ReadAgain(), _ => null, _ => true, _ => { }));

    private static ReportWindow Report()
    {
        ReportWindowViewModel model = new(new ReportToRead("lk-1", "A long report", @"<root>\work\long\REPORT.md", null, []),
            _ => null, (_, _) => new SendBackOutcome(null, string.Empty), _ => { });
        Task loading = model.LoadAsync(_ => Text);

        while (!loading.IsCompleted)
        {
            Pump();
        }

        return new ReportWindow(model);
    }
}
