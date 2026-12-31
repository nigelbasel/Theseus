using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Theseus.Model.Domain;
using Theseus.Model.Persistence;
using Theseus.Model.Running;
using Theseus.Model.Settings;
using Theseus.Tests.Projects;

namespace Theseus.Tests.Performance;

/// <summary>
/// The performance fixture: 50 live cards, 200 archived, 10 projects and a
/// 100,000-line runs.jsonl, written once to a temporary folder through the stores' own formats. Every card has a working
/// folder with a few subfolders, so the handover search has something to scan, as it has on a real machine.
/// </summary>
internal sealed class SyntheticDataFolder : IDisposable
{
    public const int LiveCards = 50;
    public const int ArchivedCards = 200;
    public const int ProjectCount = 10;
    public const int RunLines = 100_000;
    public const int LedgerLines = 10_000;

    private static readonly DateTimeOffset Start = new(2026, 6, 1, 8, 0, 0, TimeSpan.Zero);

    private SyntheticDataFolder(DataFolderPaths paths, IReadOnlyList<string> keys)
    {
        Paths = paths;
        Keys = keys;
    }

    /// <summary>Where everything is.</summary>
    public DataFolderPaths Paths { get; }

    /// <summary>Every card's key, the live ones first.</summary>
    public IReadOnlyList<string> Keys { get; }

    /// <summary>The live cards' keys.</summary>
    public IEnumerable<string> LiveKeys => Keys.Take(LiveCards);

    /// <summary>Writes the fixture to a new temporary folder.</summary>
    public static SyntheticDataFolder Create() => Create(ArchivedCards, ProjectCount, RunLines);

    private static SyntheticDataFolder Create(int archived, int projects, int runs)
    {
        string root = Path.Combine(Path.GetTempPath(), $"theseus-perf-{Guid.NewGuid():N}");
        DataFolderPaths paths = DataFolderPaths.In(root, Path.Combine(root, "plans"), Path.Combine(root, "projects"));
        List<string> keys = [.. Enumerable.Range(0, LiveCards + archived).Select(index => $"card-{index:000}")];

        Directory.CreateDirectory(root);
        WriteCards(paths, root, keys);
        WriteProjects(paths.Projects, keys, projects);
        WriteRuns(paths.Runs, root, keys, runs);
        WriteLedger(paths.Ledger, keys);
        new SettingsStore(paths.Settings).Write(TheseusSettings.Default with
        {
            PlanDirectory = paths.Plans,
            ProjectsFolder = paths.Projects,
        });

        return new SyntheticDataFolder(paths, keys);
    }

    /// <summary>
    /// The fixture as a board is after weeks of projects: each project's builds checked by verifier cards that report back
    /// to them, most archived, and each piece's folder holding its records.
    /// </summary>
    public static SyntheticDataFolder CreateWithVerifiers()
    {
        SyntheticDataFolder folder = Create();
        SyntheticVerifiers.AddTo(folder.Paths, folder.Keys, ProjectCount);

        return folder;
    }

    /// <summary>
    /// The board with verifiers, and cards in no project as well, two of them archived: the board's own commands act on those
    /// alone, as a card in a project shows inside its project's tile.
    /// </summary>
    public static SyntheticDataFolder CreateWithCardsAside() => AddCardsAside(CreateWithVerifiers());

    /// <summary>The same kinds of card and project, but few of them, for a test that measures no time: it is quick to copy and read.</summary>
    public static SyntheticDataFolder CreateSmallWithCardsAside()
    {
        const int projects = 2;
        SyntheticDataFolder folder = Create(archived: 0, projects, runs: 200);
        SyntheticVerifiers.AddTo(folder.Paths, folder.Keys, projects);

        return AddCardsAside(folder);
    }

    private static SyntheticDataFolder AddCardsAside(SyntheticDataFolder folder)
    {
        PlanStore plans = new(folder.Paths.Plans);
        BoardStore board = new(folder.Paths.Board);
        List<WorkstreamSidecar> sidecars = [.. board.Read()];

        for (int index = 0; index < 6; index++)
        {
            string key = $"aside-{index}";
            string work = WorkingFolder(folder.Paths.Root, key);
            Directory.CreateDirectory(work);
            plans.Write(key, new SessionPlan(1000 + index, $"Aside {index}", "#208DD7", work, [], null, Start.ToString("O"), "Carry on."));
            sidecars.Add(new WorkstreamSidecar(key, "New", IsBlocked: false, IsArchived: index >= 4, ColorIsManual: false,
                ReopenTomorrow: false, [], null, null, Start, Start));
        }

        board.Write(sidecars);

        return folder;
    }

    /// <summary>A card's session, with an id of the shape Claude Code gives: the stores read no file for any other.</summary>
    public static string SessionOf(string key) => new Guid(MD5.HashData(Encoding.UTF8.GetBytes(key))).ToString("D");

    /// <summary>The working folder of a card.</summary>
    public static string WorkingFolder(string root, string key) => Path.Combine(root, "work", key);

    public void Dispose()
    {
        if (Directory.Exists(Paths.Root))
        {
            Directory.Delete(Paths.Root, recursive: true);
        }
    }

    private static void WriteCards(DataFolderPaths paths, string root, List<string> keys)
    {
        PlanStore plans = new(paths.Plans);
        List<WorkstreamSidecar> sidecars = [];

        for (int index = 0; index < keys.Count; index++)
        {
            string key = keys[index];
            string folder = WorkingFolder(root, key);

            foreach (string child in new[] { "src", "tests", "docs" })
            {
                Directory.CreateDirectory(Path.Combine(folder, child));
                File.WriteAllText(Path.Combine(folder, child, "README.md"), $"# {key} {child}\n");
            }

            plans.Write(key, new SessionPlan(index, $"Workstream {index}", "#208DD7", folder, [], null,
                Start.AddHours(index).ToString("O"), "Carry on."));
            sidecars.Add(new WorkstreamSidecar(key, index % 3 == 0 ? "In progress" : "New", IsBlocked: false,
                IsArchived: index >= LiveCards, ColorIsManual: false, ReopenTomorrow: index < LiveCards, [], null,
                $"session-{index:000}", Start, Start.AddHours(index)));
        }

        new BoardStore(paths.Board).Write(sidecars);
    }

    private static void WriteProjects(string projects, List<string> keys, int count)
    {
        for (int project = 0; project < count; project++)
        {
            string home = Path.Combine(projects, $"project-{project}");
            StringBuilder body = new();

            for (int objective = 0; objective < 5; objective++)
            {
                string[] slugs = [.. keys.Skip(project * 25 + objective * 5).Take(5)];

                body.Append($"## Phase {objective}: Phase\n\n### Objective {objective}.1: Something\n- [ ] A criterion.\n- [x] Another.\n\n")
                    .Append("**Pipeline:** feature\n")
                    .Append("| Workstream | Slug | Branch | Repos |\n|---|---|---|---|\n")
                    .Append(string.Concat(slugs.Select(slug => $"| A workstream | {slug} | owner/{slug} | a-repo |\n")))
                    .Append('\n');

                foreach (string slug in slugs)
                {
                    Directory.CreateDirectory(Path.Combine(home, "work", slug));
                    File.WriteAllText(Path.Combine(home, "work", slug, "BRIEF.md"), $"# Brief: {slug}\n\nWhat to do.\n");
                }
            }

            Directory.CreateDirectory(home);
            File.WriteAllText(Path.Combine(home, "project.md"),
                TestProjectsFolder.ProjectText($"Project {project}", body: body.ToString()));
        }
    }

    private static void WriteRuns(string path, string root, List<string> keys, int lines)
    {
        using StreamWriter writer = new(path, append: false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        Random random = new(4242);
        List<Guid> open = [];

        for (int line = 0; line < lines; line++)
        {
            if (open.Count > 0 && random.Next(3) == 0)
            {
                Guid ended = open[^1];
                open.RemoveAt(open.Count - 1);
                writer.Write(JsonSerializer.Serialize(new RunEnd(ended, Start.AddMinutes(line), 0, SessionExitReason.ClosedCleanly),
                    TheseusJson.Compact));
            }
            else
            {
                string key = keys[random.Next(keys.Count)];
                Guid id = new(random.Next(), (short)line, (short)(line >> 16), [1, 2, 3, 4, 5, 6, 7, 8]);
                open.Add(id);
                writer.Write(JsonSerializer.Serialize(new SessionRun(id, $"session-{line}", key, WorkingFolder(root, key), null,
                    SessionLaunchMode.Resume, "Carry on.", key, "#208DD7", Start.AddMinutes(line), null, 1000 + line, 2000 + line,
                    null, SessionExitReason.Unknown), TheseusJson.Compact));
            }

            writer.Write('\n');
        }
    }

    private static void WriteLedger(string path, List<string> keys)
    {
        StringBuilder lines = new();

        for (int line = 0; line < LedgerLines; line++)
        {
            lines.Append(JsonSerializer.Serialize(new RunRecord(Guid.NewGuid(), keys[line % keys.Count], "project-0", $"session-{line}",
                RunReason.Owner, Start.AddMinutes(line), Start.AddMinutes(line + 20), RunOutcome.Completed, 0.42m,
                new RunTokens(1000, 2000, 300, 40000)), TheseusJson.Compact)).Append('\n');
        }

        File.WriteAllText(path, lines.ToString());
    }
}
