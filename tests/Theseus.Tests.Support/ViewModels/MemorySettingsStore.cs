using Theseus.Model.Settings;

namespace Theseus.Tests.ViewModels;

/// <summary>Settings held in memory, so a test can build a view, "restart" by building another over the same store, and look.</summary>
public sealed class MemorySettingsStore : ISettingsStore
{
    private readonly Lock _changing = new();

    /// <summary>What is stored now.</summary>
    public TheseusSettings Settings { get; set; } = TheseusSettings.Default;

    public TheseusSettings Read() => Settings;

    /// <summary>How many times settings were written.</summary>
    public int Writes { get; private set; }

    public void Write(TheseusSettings settings)
    {
        lock (_changing)
        {
            Settings = settings;
            Writes++;
        }
    }

    public bool Update(Func<TheseusSettings, TheseusSettings> change)
    {
        lock (_changing)
        {
            Write(change(Settings));
        }

        return true;
    }
}
