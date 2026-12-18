namespace Theseus.App.ViewModels;

/// <summary>What the plan's shape menu asks the owner.</summary>
/// <param name="Choose">Asks to choose one of a list (title, prompt, items); the place chosen, from 0, or null when cancelled.</param>
/// <param name="AskText">Asks for a line of text (title, prompt, starting value); null when cancelled.</param>
public sealed record PlanShapeAsks(Func<string, string, IReadOnlyList<string>, int?> Choose, Func<string, string, string, string?> AskText);
