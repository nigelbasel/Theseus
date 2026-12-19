using System.Reflection;
using Theseus.App.ViewModels;
using Theseus.Model.Markdown;
using Theseus.Model.Projects;
using Theseus.Tests.Projects;

namespace Theseus.Tests.ViewModels;

/// <summary>The overview report says it is being made until it is, and a second press meanwhile makes no second one.</summary>
[TestFixture]
public class OverviewUnderWayTests
{
    [Test]
    public async Task AReportBeingMade_IsSaidToBe_AndIsMadeOnce()
    {
        using TestProjectsFolder folder = TestProjectsFolder.Create();
        HeldRecords records = new();
        int started = 0;
        OverviewDesk desk = new(new OverviewReport(records), new OverviewPdf(DispatchProxy.Create<IDiagramDrawing, Unused>(), DispatchProxy.Create<IPdfPrinting, Unused>()),
            _ => false, () => DateTimeOffset.UnixEpoch)
        {
            Busy = _ =>
            {
                started++;

                return new MemoryStream();
            },
        };
        OverviewRequest request = new(ProjectViewFixtures.WriteOne(folder, "feature"), [], [], "Nothing is moving.", []);
        string title = request.File.Title;

        Task made = desk.OpenAsync(request);
        await desk.OpenAsync(request);

        Assert.That((desk.IsMaking(title), started), Is.EqualTo((true, 1)));

        records.Fail();
        await made;

        Assert.That(desk.IsMaking(title), Is.False);
    }

    public class Unused : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => throw new NotSupportedException();
    }

    private sealed class HeldRecords : IOverviewRecords
    {
        private readonly ManualResetEventSlim _failed = new();

        public void Fail() => _failed.Set();

        public string? ReadText(string path)
        {
            _failed.Wait(TimeSpan.FromSeconds(10));

            throw new IOException("held");
        }

        public IReadOnlyList<string> MarkdownFilesIn(string folder) => [];

        public void Write(string path, string text)
        {
        }

        public bool HasRemote(string folder) => false;
    }
}
