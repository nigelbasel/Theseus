using System.Diagnostics;
using Theseus.ViewModels.Ports;

namespace Theseus.App.Services;

/// <summary>The desktop Theseus runs on.</summary>
public sealed class WindowsDesktop : IDesktop
{
    /// <inheritdoc />
    public void Open(string target) => Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });

    /// <inheritdoc />
    public void OpenWith(string program, string file) => Process.Start(new ProcessStartInfo(program) { ArgumentList = { file }, UseShellExecute = false });

    /// <inheritdoc />
    public bool TryCopy(string text) => ClipboardText.Desktop.TryCopy(text);
}
