using Theseus.App.ViewModels;

namespace Theseus.Tests.ViewModels;

/// <summary>The board's control where nothing is put off the window's thread, so that every call has its answer as it returns.</summary>
internal sealed class AnsweredAtOnce(IBoardWorkstreamControl control)
{
    public string? Start(string key, string? instruction, string caller) => Answer(control.Start(key, instruction, caller));

    public string? Stop(string key, string caller) => Answer(control.Stop(key, caller));

    public string? Pause(string key, string caller, string? reason) => Answer(control.Pause(key, caller, reason));

    public string? Resume(string key, string? instruction, string caller) => Answer(control.Resume(key, instruction, caller));

    private static string? Answer(Task<string?> asked)
    {
        Assert.That(asked.IsCompleted, Is.True, "the call had no answer as it returned");

        return asked.GetAwaiter().GetResult();
    }
}
