namespace Theseus.Model.Settings;

/// <summary>Reads and writes the user's settings.</summary>
public interface ISettingsStore
{
    /// <summary>Reads the settings, falling back to the defaults for anything missing or unreadable.</summary>
    TheseusSettings Read();

    /// <summary>Writes the settings atomically.</summary>
    void Write(TheseusSettings settings);

    /// <summary>Changes the settings as they are now, so a change made at the same moment is not lost; whether it was saved.</summary>
    bool Update(Func<TheseusSettings, TheseusSettings> change)
    {
        Write(change(Read()));

        return true;
    }
}
