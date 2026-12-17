namespace Theseus.Tests.ViewModels;

internal sealed class Ending(Action end) : IDisposable
{
    public void Dispose() => end();
}
