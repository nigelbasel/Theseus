using Theseus.Model.Method;

namespace Theseus.Tests.Method;

/// <summary>When the plugin Theseus carries is the one a session gets.</summary>
[TestFixture]
public class BuiltInPluginTests
{
    private const string Install = @"C:\Program Files\Theseus";

    [TestCase("", "")]
    [TestCase("nigelbasel/Theseus", "agentic-factory")]
    public void WithTheseussOwnMarketplace_ItIsTheFolderBesideTheApp(string source, string plugin)
    {
        Assert.That(new BuiltInPlugin(Install, _ => true).For(new MethodMarketplace(source, plugin)), Is.EqualTo(@"C:\Program Files\Theseus\agentic-factory"));
    }

    [TestCase("team/method", "team-method")]
    [TestCase("team/method", "")]
    [TestCase("", "team-method")]
    public void WithATeamsOwnMethod_ThereIsNone(string source, string plugin)
    {
        Assert.That(new BuiltInPlugin(Install, _ => true).For(new MethodMarketplace(source, plugin)), Is.Null);
    }

    [Test]
    public void WithItsFilesMissing_ThereIsNone_SoASessionStillStarts()
    {
        Assert.That(new BuiltInPlugin(Install, _ => false).For(new MethodMarketplace("", "")), Is.Null);
    }
}
