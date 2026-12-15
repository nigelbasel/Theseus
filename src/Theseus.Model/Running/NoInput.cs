namespace Theseus.Model.Running;

internal sealed class NoInput : IHeadlessInput
{
    public void WriteLine(string line)
    {
    }

    public void Close()
    {
    }
}
