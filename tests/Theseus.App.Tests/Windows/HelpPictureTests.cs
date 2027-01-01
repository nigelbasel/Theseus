using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Theseus.App.Services;
using Theseus.App.ViewModels;
using Theseus.Model.Links;
using Theseus.Model.Locks;
using Theseus.Model.Settings;
using Theseus.Tests.ViewModels;

namespace Theseus.Tests.Windows;

/// <summary>
/// Draws the help's picture of the menu bar and toolbar from this build, over a made-up card that is ticked. Written only into the folder
/// <c>THESEUS_HELP_PICTURES</c> names.
/// </summary>
[TestFixture]
[Explicit("Writes pictures into the folder named by THESEUS_HELP_PICTURES")]
public class HelpPictureTests
{
    private const double Width = 1740;

    [Test]
    public void TheMenuBarAndToolbar()
    {
        string? folder = Environment.GetEnvironmentVariable("THESEUS_HELP_PICTURES");

        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
        {
            Assert.Ignore("Set THESEUS_HELP_PICTURES to a folder.");
        }

        MainWindowFixture.Run(
            (window, _) =>
            {
                ThemeApplier.Apply(AppTheme.Light);
                using ShellFixture made = new(new DateTimeOffset(2027, 1, 1, 9, 0, 0, TimeSpan.Zero));
                made.Card("made-up");
                string data = made.Folders.Data;
                using LocksViewModel locks = new(
                    new LockBook(new LockStateStore(Path.Combine(data, "locks.json")), new LockHistory(Path.Combine(data, "locks-history.jsonl")), new AlwaysAlive(), made.Clock),
                    () => made.Clock.UtcNow);
                made.Shell.Locks = locks;
                made.Shell.Chains = new ChainsViewModel(new LinkBook(new LinkStateStore(Path.Combine(data, "links.json")), made.Clock),
                    () => [.. made.Shell.Board.Cards], () => "briefs", () => { }, _ => { });
                made.Shell.Reconcile.Run();
                made.Shell.Board.Card("made-up")!.IsSelected = true;
                window.DataContext = made.Shell;
                window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                FrameworkElement content = (FrameworkElement)window.Content;
                content.UpdateLayout();
                ToolBar bar = (ToolBar)window.FindName("MainToolBar");
                double height = Math.Ceiling(bar.TranslatePoint(new Point(0, bar.ActualHeight), content).Y) + 4;

                DrawingVisual picture = new();

                using (DrawingContext drawing = picture.RenderOpen())
                {
                    Rect area = new(0, 0, Width, height);
                    drawing.DrawRectangle(Brushes.White, null, area);
                    drawing.DrawRectangle(
                        new VisualBrush(content) { Stretch = Stretch.None, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = area, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top },
                        null, area);
                }

                RenderTargetBitmap bitmap = new((int)Width, (int)height, 96, 96, PixelFormats.Pbgra32);
                bitmap.Render(picture);
                PngBitmapEncoder png = new();
                png.Frames.Add(BitmapFrame.Create(bitmap));

                using FileStream file = File.Create(Path.Combine(folder, "menu-and-toolbar.png"));
                png.Save(file);
            },
            size: new Size(Width, 760));
    }

    private sealed class AlwaysAlive : ILockLiveness
    {
        public string? StartOf(int processId) => "start";

        public bool IsSessionAlive(string sessionId) => true;
    }
}
