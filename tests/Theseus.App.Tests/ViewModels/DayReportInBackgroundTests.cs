using Theseus.App.ViewModels;

namespace Theseus.Tests.ViewModels;

/// <summary>The day report is read and written off the window's thread, and opens once it is ready.</summary>
[TestFixture]
public class DayReportInBackgroundTests
{
    private readonly List<(Func<Action> Read, TaskCompletionSource<Action> Landed)> _asked = [];
    private ShellFixture _fixture = null!;

    private DayReportViewModel Report => _fixture.Shell.DayReport;

    [SetUp]
    public void SetUp()
    {
        _asked.Clear();
        _fixture = new ShellFixture(new DateTimeOffset(2026, 12, 30, 9, 0, 0, TimeSpan.Zero));
        _fixture.Shell.ReadOffThread = (_, read) =>
        {
            TaskCompletionSource<Action> landed = new();
            _asked.Add((read, landed));

            return landed.Task;
        };
    }

    [TearDown]
    public void TearDown() => _fixture.Dispose();

    [Test]
    public void Open_ShowsTheReport_OnceItIsWritten()
    {
        Report.OpenCommand.Execute(null);
        (bool, bool, string) before = (Report.IsOpen, Directory.Exists(_fixture.Folders.Reports) && Directory.EnumerateFiles(_fixture.Folders.Reports).Any(), _fixture.Shell.BusyLine.Text);
        Land(0);

        Assert.That(before, Is.EqualTo((false, false, "Writing the day report…")));
        Assert.That((Report.IsOpen, File.Exists(Report.Path)), Is.EqualTo((true, true)));
    }

    [Test]
    public void ADayAskedForEarlier_NeverReplacesALaterOne()
    {
        Report.YesterdayCommand.Execute(null);
        Report.YesterdayCommand.Execute(null);
        Land(1);
        string twoDaysBack = Report.Markdown;
        Land(0);

        Assert.That((twoDaysBack.Length > 0, Report.Markdown), Is.EqualTo((true, twoDaysBack)));
    }

    private void Land(int index) => _asked[index].Landed.SetResult(_asked[index].Read());
}
