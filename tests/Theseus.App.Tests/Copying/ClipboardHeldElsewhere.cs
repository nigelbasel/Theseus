using System.Diagnostics;
using System.Text;

namespace Theseus.Tests.Copying;

/// <summary>
/// The desktop's clipboard, held open by a second process until disposed, as another program on the desktop can hold it.
/// </summary>
public sealed class ClipboardHeldElsewhere : IDisposable
{
    private const string Script = """
        Add-Type -Namespace Held -Name Clipboard -MemberDefinition '[DllImport("user32.dll")] public static extern bool OpenClipboard(IntPtr owner); [DllImport("user32.dll")] public static extern bool CloseClipboard();'
        $held = $false
        foreach ($try in 1..50) { if ([Held.Clipboard]::OpenClipboard([IntPtr]::Zero)) { $held = $true; break }; Start-Sleep -Milliseconds 100 }
        if (-not $held) { 'busy'; exit 1 }
        'held'
        [Console]::In.ReadLine() | Out-Null
        [Held.Clipboard]::CloseClipboard() | Out-Null
        """;

    private readonly Process _holder;

    public ClipboardHeldElsewhere()
    {
        ProcessStartInfo start = new("powershell.exe",
            $"-NoProfile -NonInteractive -EncodedCommand {Convert.ToBase64String(Encoding.Unicode.GetBytes(Script))}")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
        };
        _holder = Process.Start(start)!;
        string? said = _holder.StandardOutput.ReadLine();

        if (said != "held")
        {
            Dispose();
            Assert.Inconclusive($"The second process could not open the clipboard: it said '{said}'.");
        }
    }

    public void Dispose()
    {
        try
        {
            _holder.StandardInput.WriteLine();
            _holder.StandardInput.Close();

            if (!_holder.WaitForExit(10_000))
            {
                _holder.Kill();
            }
        }
        finally
        {
            _holder.Dispose();
        }
    }
}
