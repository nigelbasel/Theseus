using Theseus.Infrastructure.Persistence.Method;
using Theseus.Model.Method;

namespace Theseus.Tests.Performance;

[TestFixture]
public class HeldMethodFilesTests
{
    [Test]
    public void OpeningTheMethodScreen_ReadsItsFilesOnce()
    {
        string folder = new Theseus.Tests.Architecture.SourceTree().Root;
        HeldMethodFiles files = new(new MethodFolderFiles().Read(folder));

        _ = new MethodPages().Of(new MethodReading(files).Read(folder));

        Assert.That(files.Reads, Is.EqualTo(1));
    }
}
