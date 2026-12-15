using Theseus.Tests.Architecture;

namespace Theseus.Tests.Performance;

/// <summary>CommandBudget.txt, beside this file: every command a view model offers, and how its press is held to the budget.</summary>
internal sealed class CommandBudgetList
{
    /// <summary>Pressed with the board showing.</summary>
    public const string Board = "board";

    /// <summary>Pressed with a project open.</summary>
    public const string Project = "project";

    /// <summary>Not pressed by the tests.</summary>
    public const string NotMeasured = "not measured";

    /// <summary>Each command, as its type and property, with how it is measured.</summary>
    public IReadOnlyDictionary<string, string> Entries { get; } =
        File.ReadAllLines(Path.Combine(new SourceTree().TestProject("Theseus.App.Tests"), "Performance", "CommandBudget.txt"))
            .Where(line => line.Length > 0 && line[0] != '#')
            .Select(line => line.Split(" = ", 2))
            .ToDictionary(parts => parts[0].Trim(), parts => parts[1].Trim(), StringComparer.Ordinal);
}
