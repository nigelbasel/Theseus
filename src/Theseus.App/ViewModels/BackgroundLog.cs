namespace Theseus.App.ViewModels;

/// <summary>Where work done away from the window's thread says what it did and what went wrong.</summary>
/// <param name="Information">Logs a message template and its values.</param>
/// <param name="Error">Logs a failure with a message template and its values.</param>
public sealed record BackgroundLog(Action<string, object?[]> Information, Action<Exception, string, object?[]> Error)
{
    /// <summary>One that keeps nothing.</summary>
    public BackgroundLog()
        : this((_, _) => { }, (_, _, _) => { })
    {
    }
}
