using Theseus.Model.Method;

namespace Theseus.Model.Setup;

/// <summary>
/// Adds the team's marketplace to Claude Code and installs the method plugin from it, with Claude Code's own commands.
/// The setup shows <see cref="Commands"/> first and runs them only when the owner agrees.
/// </summary>
/// <param name="marketplace">The marketplace and plugin.</param>
/// <param name="claude">Runs Claude Code with the arguments given.</param>
public sealed class PluginInstall(MethodMarketplace marketplace, Func<IReadOnlyList<string>, ToolRun> claude)
{
    /// <summary>The commands, one to a line, as they will be run.</summary>
    public string Commands => string.Join(Environment.NewLine, marketplace.InstallCommands);

    /// <summary>
    /// Runs the commands in order and says how it went. A marketplace that is added already does not stop the install; an
    /// install that fails says what Claude Code printed.
    /// </summary>
    public string Run()
    {
        ToolRun added = claude(marketplace.InstallArguments[0]);
        ToolRun installed = claude(marketplace.InstallArguments[1]);

        if (installed.Succeeded)
        {
            return $"{marketplace.Plugin} is installed from {marketplace.Source}. Sessions started from now on get it.";
        }

        string said = added.Succeeded ? installed.Output : $"{added.Output}{Environment.NewLine}{installed.Output}".Trim();

        return $"{marketplace.Plugin} could not be installed from {marketplace.Source}: {said}";
    }
}
