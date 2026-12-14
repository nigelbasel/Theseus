namespace Theseus.Tests.ViewModels;

/// <summary>Runs an action when disposed.</summary>
internal sealed class Ending(Action end) : IDisposable
{
    public void Dispose() => end();
}
