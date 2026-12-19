using Theseus.Model.Method;

namespace Theseus.Tests.Performance;

internal sealed class HeldMethodFiles(IReadOnlyList<MethodFile> files) : IMethodFiles
{
    public int Reads { get; private set; }

    public IReadOnlyList<MethodFile> Read(string folder)
    {
        Reads++;

        return files;
    }
}
