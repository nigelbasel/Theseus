using System.Text.RegularExpressions;
using Theseus.Model.Sessions;

namespace Theseus.Tests.Plugin;

/// <summary>
/// The plugin keeps level with Theseus: every tool Theseus's server offers a session is named in the plugin's
/// "without Theseus" rules, with what to do instead or a plain "needs Theseus".
/// </summary>
[TestFixture]
public class StandaloneEquivalentsTests
{
    private static string Printed => PluginScript.Run("plugin/scripts/session-rules.js", string.Empty, "theseus");

    [Test]
    public void EveryTheseusTool_HasAStandaloneEquivalentOrSaysItNeedsTheseus()
    {
        Assert.That(Unanswered(TheseusMcp.ToolNames, Printed), Is.Empty,
            "Each tool needs a line \"- <tool>, <tool>: <what to do without Theseus>\" in plugin/without-theseus.md");
    }

    [Test]
    public void AToolAddedWithNoStandaloneEquivalent_IsFound()
    {
        Assert.That(Unanswered([.. TheseusMcp.ToolNames, "a_tool_added_later"], Printed), Is.EqualTo(new[] { "a_tool_added_later" }));
    }

    [Test]
    public void TheStandaloneEquivalents_FitClaudeCodesLimit()
    {
        Assert.That(Printed.Length, Is.LessThan(10_000), "Claude Code caps each SessionStart hook's output at 10,000 characters");
    }

    private static List<string> Unanswered(IEnumerable<string> tools, string printed)
    {
        HashSet<string> answered = Regex.Matches(printed, @"^- ([a-z_]+(?:,\s+[a-z_]+)*): \S", RegexOptions.Multiline)
            .SelectMany(line => line.Groups[1].Value.Split(',', StringSplitOptions.TrimEntries))
            .ToHashSet(StringComparer.Ordinal);

        return [.. tools.Where(tool => !answered.Contains(tool))];
    }
}
