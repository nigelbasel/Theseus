using System.Text.RegularExpressions;
using Theseus.Infrastructure.Platform.Edge;
using Theseus.Model.Markdown;
using Theseus.Tests.Architecture;

namespace Theseus.Tests.Platform.Edge;

/// <summary>Every Mermaid diagram in the repository's docs draws, the way Theseus draws them: in Edge, offline.</summary>
[TestFixture]
[NonParallelizable]
public partial class DocsDiagramsTests
{
    private static readonly TimeSpan OnePage = TimeSpan.FromMinutes(2);
    private string _folder = null!;

    [SetUp]
    public void MakeFolder()
    {
        _folder = Path.Combine(Path.GetTempPath(), "theseus-docs-diagrams-" + Guid.NewGuid().ToString("N"));
    }

    [TearDown]
    public void RemoveFolder()
    {
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (Exception stillHeld) when (stillHeld is IOException or UnauthorizedAccessException)
        {
        }
    }

    [Test]
    public async Task EveryDiagramInTheDocs_Draws()
    {
        string edge = new EdgeExecutable().Find() ?? throw new InconclusiveException("Microsoft Edge is not installed here.");
        string docs = Path.Combine(new SourceTree().Root, "docs");
        EdgeDiagramDrawing drawing = new(_folder, () => edge, OnePage);
        List<string> failed = [];
        int drawn = 0;

        // One page per run, as Theseus draws them: a run takes longer the more diagrams it draws, and the docs keep gaining them.
        foreach (string page in Directory.EnumerateFiles(docs, "*.md", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            string text = File.ReadAllText(page).Replace("\r\n", "\n", StringComparison.Ordinal);
            List<(string Where, string Text)> diagrams = [.. MermaidFence().Matches(text).Select(fence =>
                ($"{Path.GetRelativePath(docs, page)}:{text[..fence.Index].Count(each => each == '\n') + 1}", fence.Groups["body"].Value))];

            if (diagrams.Count == 0)
            {
                continue;
            }

            System.Diagnostics.Stopwatch took = System.Diagnostics.Stopwatch.StartNew();
            IReadOnlyList<DiagramDrawing> drawings = await drawing.DrawAsync([.. diagrams.Select(each => each.Text)],
                new DiagramStyle(DiagramTheme.Light, 1), CancellationToken.None);
            failed.AddRange(diagrams.Zip(drawings).Where(pair => !pair.Second.IsDrawn).Select(pair => $"{pair.First.Where}: {pair.Second.Error}"));
            drawn += diagrams.Count;
            TestContext.Progress.WriteLine($"{Path.GetRelativePath(docs, page)}: {diagrams.Count} diagrams in {took.Elapsed.TotalSeconds:0.0} s");
        }

        Assert.Multiple(() =>
        {
            Assert.That(drawn, Is.Positive);
            Assert.That(failed, Is.Empty, "Fix these diagrams; node plugin/scripts/diagrams.js <page> checks one page");
        });
    }

    [GeneratedRegex(@"^[ \t]*```[ \t]*mermaid[ \t]*\n(?<body>.*?)\n[ \t]*```", RegexOptions.Multiline | RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex MermaidFence();
}
