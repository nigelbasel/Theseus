using System.Diagnostics;
using System.Text.RegularExpressions;
using Theseus.Tests.Architecture;

namespace Theseus.Tests.Plugin;

/// <summary>
/// The fourth session-start part, "working": the method's rules for working with the owner, for changes, checks and
/// credentials, and for projects and shared machines, printed whole and within Claude Code's limit.
/// </summary>
[TestFixture]
public class SessionRulesWorkingPartTests
{
    private static readonly string[] Headings =
        ["Working with the owner", "Changes, checks and credentials", "Projects and shared machines"];

    [Test]
    public void TheWorkingPart_FitsClaudeCodesLimit_AndCarriesItsSections()
    {
        string working = Node("working");

        Assert.That(working.Length, Is.LessThan(10_000), "Claude Code caps each SessionStart hook's output at 10,000 characters");
        Assert.That(working, Does.StartWith("# The agentic factory method (method-v0.4)"));
        Assert.That(Headings.Where(heading => !working.Contains($"## {heading}", StringComparison.Ordinal)), Is.Empty);
    }

    [Test]
    public void TheWorkingPart_LosesNoRuleOfItsSections()
    {
        string readme = File.ReadAllText(Full("method/README.md"));
        string working = Node("working");
        List<string> leads = Headings
            .Select(heading => Regex.Match(readme, $@"\n## {Regex.Escape(heading)}\r?\n(.*?)(?=\n## |$)", RegexOptions.Singleline).Groups[1].Value)
            .SelectMany(body => Regex.Matches(body, @"\*\*[^*\r\n]+\*\*").Select(match => match.Value))
            .ToList();

        Assert.That(leads, Has.Count.GreaterThan(25));
        Assert.That(leads.Where(lead => !working.Contains(lead, StringComparison.Ordinal)), Is.Empty);
    }

    [Test]
    public void TheWorkingPart_NamesNoTeamsOwnSystems()
    {
        Assert.That(Node("working"), Does.Not.Match(@"(?i)nurtur|briefyourmarket|atlassian\.net|tfs\."));
    }

    [Test]
    public void TheWorkingPart_LeavesOutWhereARuleCameFrom()
    {
        string printed = Node("working");

        Assert.That(printed, Does.Not.Match(@"\bP\d+\b"));
        Assert.That(printed, Does.Not.Contain("Added for `method-v0."));
    }

    private static string Node(string part)
    {
        string? node = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator)
            .Select(directory => Path.Combine(directory, "node.exe"))
            .FirstOrDefault(File.Exists);
        if (node is null)
        {
            Assert.Ignore("Node is not installed here.");
        }

        ProcessStartInfo start = new ProcessStartInfo(node!, $"\"{Full("plugin/scripts/session-rules.js")}\" {part}")
        {
            RedirectStandardOutput = true,
            UseShellExecute = false,
        };

        using Process process = Process.Start(start)!;
        string output = process.StandardOutput.ReadToEnd();
        process.WaitForExit(30_000);
        return output;
    }

    private static string Full(string relative) => Path.GetFullPath(Path.Combine(new SourceTree().Root, relative));
}
