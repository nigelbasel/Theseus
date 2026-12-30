using Theseus.Model.Method;

namespace Theseus.Tests.Method;

/// <summary>The Method window's top line.</summary>
[TestFixture]
public class MethodLocationTests
{
    [Test]
    public void TheCopyTheseusCarries_IsSaidToBeReplacedByAnUpdate_AndNotToBeInstalled()
    {
        BuiltInPlugin carried = new BuiltInPlugin(@"C:\Theseus", _ => true);

        string said = new MethodFolder(() => string.Empty, () => carried.For(new MethodMarketplace(null, null))).Find()!.Said;

        Assert.That(said, Is.EqualTo(@"C:\Theseus\agentic-factory (a copy: an update replaces it, and any edits made here)"));
    }
}
