namespace Theseus.Model.Method;

/// <summary>Finds the method: the folder the setting names, else the method plugin's: the copy that comes with Theseus, or the team's.</summary>
/// <param name="setting">The Method folder setting; empty when not set.</param>
/// <param name="plugin">The method plugin's folder, the copy Theseus carries or an installed one, or null when there is neither.</param>
public sealed class MethodFolder(Func<string> setting, Func<string?> plugin)
{
    /// <summary>Where the method is, or null when neither says.</summary>
    public MethodLocation? Find()
    {
        string chosen = setting().Trim();

        if (chosen.Length > 0)
        {
            return new MethodLocation(chosen, false);
        }

        return plugin() is { Length: > 0 } installed ? new MethodLocation(installed, true) : null;
    }
}
