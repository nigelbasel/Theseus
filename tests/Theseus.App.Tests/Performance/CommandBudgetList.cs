using Theseus.Tests.Architecture;

namespace Theseus.Tests.Performance;

/// <summary>CommandBudget.txt, beside this file: every command a view model offers, and how its press is held to the budget.</summary>
internal sealed class CommandBudgetList
{
    /// <summary>Pressed with the board showing.</summary>
    public const string Board = "board";

    /// <summary>Pressed with a project open.</summary>
    public const string Project = "project";

    /// <summary>Ends the entry of a command that still holds the window's thread, so is not pressed.</summary>
    public const string KnownSlow = ", known slow";

    /// <summary>Begins the entry of a command that only passes the press on; the command it passes it to follows.</summary>
    public const string PassesTo = "passes to ";

    /// <summary>The state an entry names, whether or not its command is known to be slow.</summary>
    public static string StateOf(string entry) => entry.EndsWith(KnownSlow, StringComparison.Ordinal) ? entry[..^KnownSlow.Length] : entry;

    /// <summary>Each command, as its type and property, with how it is measured.</summary>
    public IReadOnlyDictionary<string, string> Entries { get; } =
        File.ReadAllLines(Path.Combine(new SourceTree().TestProject("Theseus.App.Tests"), "Performance", "CommandBudget.txt"))
            .Where(line => line.Length > 0 && line[0] != '#')
            .Select(line => line.Split(" = ", 2))
            .ToDictionary(parts => parts[0].Trim(), parts => parts[1].Trim(), StringComparer.Ordinal);

    /// <summary>Each command that only passes the press on, with the one it passes it to.</summary>
    public IEnumerable<KeyValuePair<string, string>> PassedOn => Entries.Where(entry => entry.Value.StartsWith(PassesTo, StringComparison.Ordinal))
        .Select(entry => KeyValuePair.Create(entry.Key, entry.Value[PassesTo.Length..]));
}
