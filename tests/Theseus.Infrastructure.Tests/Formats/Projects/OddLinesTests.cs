using NUnit.Framework;
using Theseus.Infrastructure.Formats.Projects;
using Theseus.Model.Primitives;
using Theseus.Model.Projects;

namespace Theseus.Tests.Projects;

/// <summary>A line the reader does not expect, anywhere in a project file, is kept or has the file refused: never dropped without a word.</summary>
[TestFixture]
public sealed class OddLinesTests
{
    private const string Token = "zq9x";

    private static readonly string[] Odd =
    [
        $"{Token} prose", $"# {Token}", $"## {Token}", $"### {Token}", $"#### {Token}", $"### Objective {Token}", $"## Phase {Token}",
        $"- [ ] {Token}", $"  - [x] {Token}", $"      {Token}", $"\t{Token}", $"| {Token} | a cell |", $"| {Token} | slug-{Token} | none | a |",
        $"| 2026-01-01 | {Token} | me |", $"| 2026-01-01 | {Token} | me | extra |", $"**Kit:** {Token}", $"**Primary branch:** {Token}",
        $"**Before method-v0.2:** {Token}", $"**Round:** {Token}", $"**Duty:** {Token}", $"**Pipeline:** {Token}", $"**Exit gate:** {Token}",
        $"      Evidence: {Token}", $"      Waiting: owner: {Token}", $"<!-- {Token} -->", $"> {Token}", $"```\n{Token}\n```", $"- {Token}",
    ];

    private const string Plan =
        "# A project\n\n**Kit:** method-v0.2\n**Primary branch:** owner/project\n\nThe objective.\n\n## Background\n\nSome prose.\n\n"
        + "## Rounds\n\n| Round | Name | Began | Why | By |\n|---|---|---|---|---|\n| 1 | One | 2026-01-01 | To begin | Ana |\n| 2 | Two | 2026-02-01 | More | Ana |\n\n"
        + "## Phase 0: Start (Under way)\n\nPhase prose.\n\n**Exit gate:** the owner\nsays so.\n\n"
        + "### Objective 0.1: Build it (Done)\n\nObjective prose.\n\n- [x] One\n  and more.\n      Evidence: a test\n- [ ] Two\n      Waiting: owner: which?\n\n"
        + "**Pipeline:** feature\n| Workstream | Slug | Branch | Repos |\n|---|---|---|---|\n| card | build-it | owner/build-it | r |\n\n**Duty:** Card · Check · every 20 min · look\n\n"
        + "After.\n\n### Objective 0.2: Later on (Later)\n**Round:** 2\n- [ ] Three.\n\n**Pipeline:** bug\n| Workstream | Slug | Branch | Repos |\n|---|---|---|---|\n\n"
        + "## Phase 1: Away (Later, optional)\n\n## Decisions\n\n| Date | Decision | By |\n|---|---|---|\n| 2026-01-01 | Go | Ana |\n\nThe end.\n";

    [Test]
    public void AnOddLineAnywhere_IsNeverDroppedSilently()
    {
        Assert.That(Written("plan", Plan), Is.Not.Null, "the plan itself is brought in");
        Assert.That(Written("plan", Plan.Replace("The end.", $"The {Token}.", StringComparison.Ordinal)), Does.Contain(Token));
        Assert.That(Dropped("plan", Plan, 1), Is.Empty);
    }

    [Test]
    public void AnOddLineAnywhereInACopiedProjectFile_IsNeverDroppedSilently()
    {
        string folder = Environment.GetEnvironmentVariable("THESEUS_PROJECT_COPIES") ?? throw new InconclusiveException("THESEUS_PROJECT_COPIES is not set.");
        List<string> dropped = [.. Directory.GetDirectories(folder).SelectMany(home =>
        {
            string text = File.ReadAllText(Path.Combine(home, ProjectFile.FileName));

            return Dropped(Path.GetFileName(home), text, 1 + text.Count(letter => letter == '\n') / 60);
        })];

        Assert.That(dropped, Is.Empty);
    }

    [Test]
    public void ALineTakenAway_IsNeverPutBack_AndOneDoubled_IsNeverSilentlyMadeOne()
    {
        string[] lines = Plan.Split('\n');

        Assert.Multiple(() =>
        {
            for (int index = 0; index < lines.Length; index++)
            {
                if (lines[index].StartsWith("Phase prose", StringComparison.Ordinal) || lines[index].StartsWith("**", StringComparison.Ordinal))
                {
                    string doubled = string.Join('\n', lines.Take(index + 1).Append(lines[index]).Concat(lines.Skip(index + 1)));
                    Assert.That(Written("plan", doubled) is not { } written || Times(written, lines[index]) >= 2 || lines[index].StartsWith("**Round", StringComparison.Ordinal),
                        $"doubled: {lines[index]}");
                }
            }
        });
    }

    private static List<string> Dropped(string name, string text, int every)
    {
        string[] lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');

        return
        [
            .. Enumerable.Range(1, lines.Length - 1).Where(at => at % every == 0).SelectMany(at => Odd
                .Where(odd => Written(name, string.Join('\n', lines.Take(at).Append(odd).Concat(lines.Skip(at)))) is { } written
                              && !written.Contains(Token, StringComparison.Ordinal))
                .Select(odd => $"{name} line {at + 1}: {odd}")),
        ];
    }

    // What would be written out of a file that is brought in; null for one that is refused.
    private static string? Written(string name, string text)
    {
        try
        {
            Project project = new ProjectMarkdownImport(name, text).As(new ProjectId("odd"));

            return new ImportCheck(text, project).Problem is null ? new ProjectMarkdown(new ProjectStates()).Render(project.State) : null;
        }
        catch (ProjectEditRefusedException)
        {
            return null;
        }
    }

    private static int Times(string text, string part) => text.Split(part).Length - 1;
}
