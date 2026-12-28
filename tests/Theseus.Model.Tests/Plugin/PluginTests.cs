using System.Text.Json;
using System.Text.RegularExpressions;
using Theseus.Model.Guards;
using Theseus.Model.Launching;

namespace Theseus.Tests.Plugin;

/// <summary>
/// The agentic-factory plugin, which carries the method to plain Claude Code on any OS.
/// The repo is its own marketplace and the plugin's root, so the hooks run the guards in tools/ and the skills read
/// method/ where they are: nothing is copied, and these tests hold the pieces together.
/// </summary>
[TestFixture]
public class PluginTests
{
    private static readonly string[] Stages = ["research", "spec", "plan", "implement", "verify", "review"];

    private static readonly string[] Commands = ["new-project", "new-workstream", "handoff", "report", "verifier", "check", "lead"];

    [Test]
    public void TheMarketplace_ListsThePluginFromTheRepoRoot()
    {
        using JsonDocument marketplace = Json(".claude-plugin", "marketplace.json");
        JsonElement plugin = marketplace.RootElement.GetProperty("plugins").EnumerateArray().Single();

        Assert.That(marketplace.RootElement.GetProperty("name").GetString(), Is.EqualTo("theseus"));
        Assert.That(plugin.GetProperty("name").GetString(), Is.EqualTo("agentic-factory"));
        Assert.That(plugin.GetProperty("source").GetString(), Is.EqualTo("./"));
    }

    [Test]
    public void EveryPathTheManifestAndHooksName_Exists()
    {
        using JsonDocument manifest = Json(".claude-plugin", "plugin.json");
        using JsonDocument hooks = Json("plugin", "hooks", "hooks.json");

        List<string> named = manifest.RootElement.GetProperty("skills").EnumerateArray().Select(skill => skill.GetString()!)
            .Append(manifest.RootElement.GetProperty("hooks").GetString()!)
            .Concat(Regex.Matches(hooks.RootElement.GetRawText(), @"\$\{CLAUDE_PLUGIN_ROOT\}/([^""]+)")
                .Select(match => match.Groups[1].Value))
            .ToList();

        Assert.That(named, Has.Count.GreaterThanOrEqualTo(5));
        Assert.That(named.Where(path => !File.Exists(PluginScript.Full(path)) && !Directory.Exists(PluginScript.Full(path))), Is.Empty);
    }

    [Test]
    public void TheGuards_RunOnEveryToolAndBlockWhenTheyCannotRun()
    {
        using JsonDocument hooks = Json("plugin", "hooks", "hooks.json");
        JsonElement guards = hooks.RootElement.GetProperty("hooks").GetProperty("PreToolUse").EnumerateArray()
            .Single(group => group.GetProperty("matcher").GetString() == "*");
        List<JsonElement> commands = guards.GetProperty("hooks").EnumerateArray().ToList();

        Assert.That(guards.GetProperty("matcher").GetString(), Is.EqualTo("*"));
        Assert.That(commands.Select(hook => hook.GetProperty("args")[0].GetString()), Is.EquivalentTo(new[]
        {
            "${CLAUDE_PLUGIN_ROOT}/tools/guards/trunk-guard.js",
            "${CLAUDE_PLUGIN_ROOT}/tools/holdout/holdout-guard.js",
            "${CLAUDE_PLUGIN_ROOT}/tools/guards/no-nul-redirect-guard.js",
        }));
        Assert.That(commands.Select(hook => hook.GetProperty("onFailure").GetString()), Is.All.EqualTo("block"));
        Assert.That(commands.Select(hook => hook.GetProperty("command").GetString()), Is.All.EqualTo("node"));
    }

    [Test]
    public void TheGettingStartedGuide_CountsAndNamesEveryGuardThePluginRuns()
    {
        Dictionary<string, string> names = new()
        {
            ["trunk-guard.js"] = "trunk guard",
            ["holdout-guard.js"] = "holdout guard",
            ["no-nul-redirect-guard.js"] = "null-device guard",
            ["secrets-guard.js"] = "secrets guard",
        };
        using JsonDocument hooks = Json("plugin", "hooks", "hooks.json");
        List<string> guards = [.. hooks.RootElement.GetProperty("hooks").GetProperty("PreToolUse").EnumerateArray()
            .SelectMany(group => group.GetProperty("hooks").EnumerateArray())
            .Select(hook => Path.GetFileName(hook.GetProperty("args")[0].GetString()!))];
        string guide = File.ReadAllText(PluginScript.Full("docs/getting-started.md")).ReplaceLineEndings(" ");
        string[] counted = ["no", "one", "two", "three", "four", "five", "six", "seven"];

        Assert.That(guards, Is.SubsetOf(names.Keys), "a guard the plugin runs has no name here");
        Assert.That(guide, Does.Contain($"- **{counted[guards.Count]} guards**."));
        Assert.That(guards.Where(guard => !guide.Contains($"**{names[guard]}**", StringComparison.Ordinal)), Is.Empty, "named in the guide");
    }

    [Test]
    public void TheGettingStartedGuide_NamesEveryGuardOptionsInstalls()
    {
        string guide = File.ReadAllText(PluginScript.Full("docs/getting-started.md")).ReplaceLineEndings(" ");
        string line = Regex.Match(guide, @"\*\*The guards\*\*: the ([^,]+(?:, [^,]+)*?) guards, each").Groups[1].Value;

        Assert.That(GuardCatalog.All.Select(guard => guard.Name.Replace(" guard", string.Empty, StringComparison.Ordinal))
            .Where(name => !Regex.IsMatch(line, $@"\b{Regex.Escape(name)}\b")), Is.Empty, $"named in: {line}");
    }

    [Test]
    public void TheSecretsGuard_RunsOnEveryShellCall_AndBlocksWhenItCannotRun()
    {
        using JsonDocument hooks = Json("plugin", "hooks", "hooks.json");
        JsonElement shell = hooks.RootElement.GetProperty("hooks").GetProperty("PreToolUse").EnumerateArray()
            .Single(group => group.GetProperty("matcher").GetString() == "Bash|PowerShell");
        JsonElement guard = shell.GetProperty("hooks").EnumerateArray().Single();

        Assert.That(guard.GetProperty("args")[0].GetString(), Is.EqualTo("${CLAUDE_PLUGIN_ROOT}/tools/guards/secrets-guard.js"));
        Assert.That(guard.GetProperty("onFailure").GetString(), Is.EqualTo("block"));
    }

    [Test]
    public void EachStageAndCommand_HasASkillNamedForIt()
    {
        foreach (string? skill in Stages.Concat(Commands))
        {
            string text = File.ReadAllText(PluginScript.Full($"plugin/skills/{skill}/SKILL.md"));

            Assert.That(text, Does.StartWith("---"), skill);
            Assert.That(text, Does.Contain($"\nname: {skill}\n").Or.Contain($"\nname: {skill}\r\n"), skill);
            Assert.That(text, Does.Contain("\ndescription: ").Or.Contain("\r\ndescription: "), skill);
        }
    }

    [Test]
    public void EveryMethodFileASkillNames_Exists()
    {
        List<string> named = Directory.EnumerateFiles(PluginScript.Full("plugin/skills"), "SKILL.md", SearchOption.AllDirectories)
            .SelectMany(file => Regex.Matches(File.ReadAllText(file), @"\$\{CLAUDE_PLUGIN_ROOT\}/([^`""\s]+)"))
            .Select(match => match.Groups[1].Value.TrimEnd('/', ')', '.', ','))
            .Distinct()
            .ToList();

        Assert.That(named, Is.Not.Empty);
        Assert.That(named.Where(path => !File.Exists(PluginScript.Full(path)) && !Directory.Exists(PluginScript.Full(path))), Is.Empty);
    }

    [Test]
    public void TheSessionRules_FitClaudeCodesLimitAndCarryEverySection()
    {
        string standing = PluginScript.Run("plugin/scripts/session-rules.js", string.Empty, "standing");
        string ladder = PluginScript.Run("plugin/scripts/session-rules.js", string.Empty, "ladder");

        Assert.That(standing.Length, Is.LessThan(10_000), "Claude Code caps each SessionStart hook's output at 10,000 characters");
        Assert.That(ladder.Length, Is.LessThan(10_000), "Claude Code caps each SessionStart hook's output at 10,000 characters");
        Assert.That(standing, Does.Contain("## Rules that hold everywhere"));
        Assert.That(standing, Does.Contain("## Branches, worktrees and merging"));
        Assert.That(ladder, Does.Contain("## Working unattended: decide, record, or park"));
    }

    [Test]
    public void TheCodingRules_ArePrintedWhole_WithinClaudeCodesLimit()
    {
        string coding = PluginScript.Run("plugin/scripts/session-rules.js", string.Empty, "coding");
        string file = File.ReadAllText(PluginScript.Full("method/coding-rules.md")).ReplaceLineEndings();
        string firstRuleOnwards = file[file.IndexOf("## ", StringComparison.Ordinal)..].Trim();

        Assert.That(coding.Length, Is.LessThan(10_000), "Claude Code caps each SessionStart hook's output at 10,000 characters");
        Assert.That(coding, Does.StartWith("# The agentic factory method (method-v"));
        Assert.That(coding.ReplaceLineEndings(), Does.Contain(firstRuleOnwards));
    }

    [Test]
    public void TheSessionStartHooks_PrintEveryPart()
    {
        using JsonDocument hooks = Json("plugin", "hooks", "hooks.json");
        List<string?> parts = hooks.RootElement.GetProperty("hooks").GetProperty("SessionStart").EnumerateArray().Single()
            .GetProperty("hooks").EnumerateArray()
            .Select(hook => hook.GetProperty("args")[1].GetString())
            .ToList();

        Assert.That(parts, Is.EqualTo(new[] { "standing", "ladder", "working", "coding", "theseus", "lead" }));
    }

    [Test]
    public void ALeadsSession_HearsTheLeadSkill_WithinClaudeCodesLimit()
    {
        string heard = PluginScript.Run("plugin/scripts/session-rules.js", string.Empty, "lead",
            new Dictionary<string, string> { [SessionEnvironment.LeadVariable] = SessionEnvironment.LeadValue }).ReplaceLineEndings();
        string skill = File.ReadAllText(PluginScript.Full("plugin/skills/lead/SKILL.md")).ReplaceLineEndings();

        Assert.Multiple(() =>
        {
            Assert.That(heard.Length, Is.LessThan(10_000), "Claude Code caps each SessionStart hook's output at 10,000 characters");
            Assert.That(heard, Does.StartWith("# The agentic factory method (method-v").And.Contain("you lead this project"));
            Assert.That(heard, Does.Contain(skill[skill.IndexOf("## ", StringComparison.Ordinal)..].Trim()), "the same text as the skill");
        });
    }

    [Test]
    public void ASessionThatIsNotTheLeads_HearsNothingOfTheLeadSkill()
    {
        Assert.That(PluginScript.Run("plugin/scripts/session-rules.js", string.Empty, "lead"), Is.Empty);
    }

    [TestCase("## Keep the plan true", "set_waiting", "move_criterion")]
    [TestCase("## Run the cards", "propose_workstream", "in parallel", "without asking", "never a card on the main board", "table of the cards in your handover")]
    [TestCase("## Reviews and tests", "settle_checks", "never put to the owner")]
    [TestCase("## Finish the work", "primary branch", "worktree and branches")]
    [TestCase("## Ask the owner", "question tool and `ask_owner`", "One decision at a time", "never a plan number", "Mechanical steps are yours")]
    public void TheLeadSkill_HoldsEachRuleOfALead(string section, params string[] rules)
    {
        string skill = File.ReadAllText(PluginScript.Full("plugin/skills/lead/SKILL.md")).ReplaceLineEndings("\n");
        int start = skill.IndexOf(section, StringComparison.Ordinal);
        int end = skill.IndexOf("\n## ", start + 1, StringComparison.Ordinal);
        string text = Regex.Replace(skill[start..(end < 0 ? skill.Length : end)], @"\s+", " ");

        Assert.That(rules.Where(rule => !text.Contains(rule, StringComparison.Ordinal)), Is.Empty);
    }

    [Test]
    public void TheSessionRules_LoseNoRuleOfTheirSections()
    {
        string readme = File.ReadAllText(PluginScript.Full("method/README.md"));
        string printed = PluginScript.Run("plugin/scripts/session-rules.js", string.Empty, "standing")
                      + PluginScript.Run("plugin/scripts/session-rules.js", string.Empty, "ladder");
        string[] headings = ["Rules that hold everywhere", "Branches, worktrees and merging", "Working unattended: decide, record, or park"];
        List<string> leads = headings
            .Select(heading => Regex.Match(readme, $@"\n## {Regex.Escape(heading)}\r?\n(.*?)(?=\n## |$)", RegexOptions.Singleline).Groups[1].Value)
            .SelectMany(body => Regex.Matches(body, @"\*\*[^*\r\n]+\*\*").Select(match => match.Value))
            .ToList();

        Assert.That(leads, Has.Count.GreaterThan(25));
        Assert.That(leads.Where(lead => !printed.Contains(lead, StringComparison.Ordinal)), Is.Empty);
    }

    [Test]
    public void TheSessionRules_LeaveOutWhereARuleCameFrom()
    {
        string printed = PluginScript.Run("plugin/scripts/session-rules.js", string.Empty, "standing")
                      + PluginScript.Run("plugin/scripts/session-rules.js", string.Empty, "ladder");

        Assert.That(printed, Does.Not.Match(@"\bP\d+\b"));
        Assert.That(printed, Does.Not.Contain("Added for `method-v0.3`"));
    }

    [Test]
    public void ThePublicPluginFiles_NameNoInternalHost()
    {
        IEnumerable<string> files = Directory.EnumerateFiles(PluginScript.Full("plugin"), "*", SearchOption.AllDirectories)
            .Concat(Directory.EnumerateFiles(PluginScript.Full(".claude-plugin")))
            .Append(PluginScript.Full("docs/getting-started.md"));
        Regex internalHost = new Regex(@"nurtur|briefyourmarket|atlassian\.net|tfs\.", RegexOptions.IgnoreCase);

        Assert.That(files.Where(file => internalHost.IsMatch(File.ReadAllText(file))).Select(Path.GetFileName), Is.Empty);
    }

    private static JsonDocument Json(params string[] parts) => JsonDocument.Parse(File.ReadAllText(PluginScript.Full(Path.Combine(parts))));
}
