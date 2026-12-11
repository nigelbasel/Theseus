namespace Theseus.Tests.Architecture;

/// <summary>
/// The application class only hands start-up to the composition root and stops what it started: every object Theseus
/// builds is built in <c>App/Composition</c>, one module a feature (VSC-01).
/// </summary>
public sealed class CompositionRootTests
{
    private readonly SourceTree _source = new();

    [Test]
    public void TheApplicationClass_BuildsOnlyTheStartAndTheCompositionRoot()
    {
        CSharpCode app = new ProjectSources(_source.App).Files.Single(file => file.Path == Path.Combine(_source.App, "App.xaml.cs"));
        IEnumerable<string> built = System.Text.RegularExpressions.Regex.Matches(app.Code, @"\bnew\s+(\w+)")
            .Select(match => match.Groups[1].Value)
            .Where(type => type is not ("StartupState" or "TheseusComposition"));

        Assert.That(built, Is.Empty, "App.xaml.cs builds objects; build them in a module under App/Composition");
    }

    [TestCase("_runs.Wire(")]
    [TestCase("_server.Serve(")]
    public void NoDutyRuns_UntilASessionHasWhatItStartsWith(string needed)
    {
        CSharpCode root = new ProjectSources(_source.App).Files.Single(file => Path.GetFileName(file.Path) == "TheseusComposition.cs");
        int duties = root.Code.IndexOf("_duties.Wire(", StringComparison.Ordinal);
        int wired = root.Code.IndexOf(needed, StringComparison.Ordinal);

        Assert.That(wired, Is.InRange(0, duties), "a refresh while Theseus starts would start a duty's card without it");
    }

    [Test]
    public void TheApplicationClass_StaysAHandful_OfLines()
    {
        CSharpCode app = new ProjectSources(_source.App).Files.Single(file => file.Path == Path.Combine(_source.App, "App.xaml.cs"));
        int lines = app.Code.Split('\n').Count(line => line.Trim().Length > 0);

        Assert.That(lines, Is.LessThanOrEqualTo(40), "App.xaml.cs has grown; wiring belongs in a module under App/Composition");
    }
}
