namespace Theseus.Tests.Windows;

/// <summary>A side panel's members as MainWindow binds them: whether it is open, and the command that opens or closes it.</summary>
internal sealed class FakePanel
{
    /// <summary>Whether the panel is open.</summary>
    public bool IsOpen { get; set; }

    /// <summary>The panel's tab, as the side panel's selector names it.</summary>
    public string TabText => "Locks";

    /// <summary>The lock panel's line for a run held back for memory; empty when none.</summary>
    public string MemoryHold => string.Empty;

    public string MemoryFree => string.Empty;

    /// <summary>Opens or closes the panel.</summary>
    public RecordingCommand ToggleCommand { get; } = new();
}
