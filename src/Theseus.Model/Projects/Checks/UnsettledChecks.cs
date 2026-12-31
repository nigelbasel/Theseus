using System.Globalization;

namespace Theseus.Model.Projects;

/// <summary>What the owner is told of a step its review and tests paused: what was last found, whether it has been fixed since, and what to do.</summary>
/// <param name="Checks">The step's passes.</param>
/// <param name="CommitsSince">How many commits its branch has had since the last pass, or null when that is not known.</param>
public sealed record UnsettledChecks(CheckHistory Checks, int? CommitsSince)
{
    public string Text =>
        $"It is paused after {Passes(Checks.Passes.Count)} of review and tests. {Asked}{Found} {Since}";

    private string Asked => Checks.OwnerAskedBecause is { } why ? $"The project's lead asks for your decision: {why.TrimEnd('.')}. " : string.Empty;

    private string Found => Checks.Sticking is { } sticking ? $"Last found: {sticking.TrimEnd('.')}." : "The last pass names nothing it found.";

    private string Since => CommitsSince switch
    {
        null => "Theseus does not know yet whether it has been fixed since: run review and tests again to find out, or send it back with a note.",
        0 => "It has not been fixed since, as nothing has been committed: send it back with a note, or accept it as it stands.",
        1 => "1 commit has been made since, and no pass has checked it: run review and tests again to see whether it is fixed.",
        { } count => $"{count.ToString("N0", CultureInfo.InvariantCulture)} commits have been made since, and no pass has checked them: "
                     + "run review and tests again to see whether it is fixed.",
    };

    private static string Passes(int count) => count == 1 ? "1 pass" : $"{count.ToString("N0", CultureInfo.InvariantCulture)} passes";
}
