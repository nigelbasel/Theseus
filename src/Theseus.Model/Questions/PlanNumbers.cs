using System.Text.RegularExpressions;

namespace Theseus.Model.Questions;

/// <summary>
/// Finds a phase, objective or criterion named by its number in words meant for the owner, who knows the plan by its titles.
/// Quoted text is left alone, since a title may itself hold a number.
/// </summary>
public sealed partial class PlanNumbers
{
    /// <summary>Why the words cannot be put to the owner, naming the number found, or null when none is.</summary>
    /// <param name="texts">The question, its options and its reason; a null or empty one says nothing.</param>
    public string? WhyRefused(params IEnumerable<string?> texts)
    {
        ArgumentNullException.ThrowIfNull(texts);

        string? found = texts.OfType<string>()
            .Select(text => Numbered().Match(Quoted().Replace(text, string.Empty)))
            .FirstOrDefault(match => match.Success)?.Value;

        return found is null
            ? null
            : $"\"{found}\" is a plan number, which the owner cannot place. Say its title instead, so the question reads with no plan open.";
    }

    [GeneratedRegex(@"\b(?:phases?|objectives?|criterion|criteria)\s+(?:number\s+|no\.?\s*|#)?\d+(?:\.\d+)*[a-z]?\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Numbered();

    [GeneratedRegex("\"[^\"\n]*\"|“[^”\n]*”")]
    private static partial Regex Quoted();
}
