using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Theseus.App;

namespace Theseus.Tests.Windows;

/// <summary>
/// The busy line under the toolbar comes and goes without moving the board: its place is kept while nothing is under way.
/// </summary>
[TestFixture]
[NonParallelizable]
public class BusyLineLayoutTests
{
    [Test]
    public void TheBoardsTop_StaysPut_AsTheBusyLineShowsAndHides() =>
        MainWindowFixture.Run((window, shell) =>
        {
            FrameworkElement line = (FrameworkElement)window.FindName("BusyLine");
            DockPanel dock = (DockPanel)line.Parent;
            FrameworkElement board = (FrameworkElement)dock.Children[^1];
            double idle = Top(board, window);

            Assert.That(Delay(line), Is.EqualTo(TimeSpan.FromSeconds(0.4)), "a quick pass does not show the line");

            using (shell.BusyLine.Begin("Reading the projects"))
            {
                Settle(window, TimeSpan.FromMilliseconds(600));
                Assert.That(line.Visibility, Is.EqualTo(Visibility.Visible), "it shows once the work has lasted 0.4 s");
                Assert.That(Top(board, window), Is.EqualTo(idle).Within(0.5), "the board does not move down when the line shows");
            }

            Settle(window, TimeSpan.FromMilliseconds(100));
            Assert.That(line.Visibility, Is.Not.EqualTo(Visibility.Visible));
            Assert.That(Top(board, window), Is.EqualTo(idle).Within(0.5), "the board does not move up when the line hides");
        });

    private static TimeSpan Delay(FrameworkElement line) =>
        line.Style.Triggers.OfType<DataTrigger>().SelectMany(trigger => trigger.EnterActions).OfType<BeginStoryboard>()
            .SelectMany(begin => begin.Storyboard.Children).OfType<ObjectAnimationUsingKeyFrames>()
            .SelectMany(animation => animation.KeyFrames.Cast<ObjectKeyFrame>()).Single().KeyTime.TimeSpan;

    private static double Top(FrameworkElement element, MainWindow window)
    {
        FrameworkElement content = (FrameworkElement)window.Content;
        content.UpdateLayout();

        return element.TranslatePoint(new Point(0, 0), content).Y;
    }

    private static void Settle(MainWindow window, TimeSpan time)
    {
        DispatcherFrame frame = new();
        DispatcherTimer timer = new(time, DispatcherPriority.Background, (sender, _) =>
        {
            ((DispatcherTimer)sender!).Stop();
            frame.Continue = false;
        }, window.Dispatcher);
        timer.Start();
        Dispatcher.PushFrame(frame);
    }
}
