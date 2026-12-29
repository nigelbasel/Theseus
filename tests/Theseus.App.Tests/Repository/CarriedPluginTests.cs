using Theseus.Model.Method;
using Theseus.Tests.Architecture;

namespace Theseus.Tests.Repository;

/// <summary>The build carries the plugin it was made with, whole, beside the app: the installer packages this output.</summary>
[TestFixture]
public class CarriedPluginTests
{
    private static readonly string[] Parts = [".claude-plugin", "plugin", "method", "tools/guards", "tools/holdout", "tools/diagrams"];

    private readonly string _root = new SourceTree().Root;

    [Test]
    public void TheAppsOutput_HoldsEveryFileOfThePlugin_AsTheRepoHasIt()
    {
        string? carried = new BuiltInPlugin(AppContext.BaseDirectory, File.Exists).For(new MethodMarketplace("", ""));
        Assert.That(carried, Is.Not.Null, "beside the app");

        List<string> files = [.. Parts.SelectMany(part => Directory.EnumerateFiles(Path.Combine(_root, part), "*", SearchOption.AllDirectories))
            .Select(file => Path.GetRelativePath(_root, file))];

        Assert.That(files, Has.Count.GreaterThan(20));
        Assert.That(files.Where(file => !File.Exists(Path.Combine(carried!, file))
            || !File.ReadAllBytes(Path.Combine(carried!, file)).AsSpan().SequenceEqual(File.ReadAllBytes(Path.Combine(_root, file)))), Is.Empty);
    }
}
