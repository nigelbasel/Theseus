using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Theseus.Model.Domain;
using Theseus.Model.Links;
using Theseus.Model.Persistence;

namespace Theseus.Tests.Performance;

/// <summary>
/// What weeks of projects leave on a board, added to the synthetic fixture: verifier cards reporting back to the builds
/// they check, most of them archived; each project's cards named in its tables; a home code repo each project names but
/// no card has cloned, as when the cards work in a notes folder; and the records each piece writes beside its brief.
/// </summary>
internal static class SyntheticVerifiers
{
    public const int PerProject = 30;
    public const int LivePerProject = 3;
    public const int RecordsPerPiece = 6;

    private static readonly DateTimeOffset Start = new(2026, 6, 1, 8, 0, 0, TimeSpan.Zero);
    private static readonly string[] RecordNames = ["SPEC.md", "PLAN.md", "REVIEW.md", "TESTS.md", "REPORT.md", "NOTES.md"];

    public static void AddTo(DataFolderPaths paths, IReadOnlyList<string> keys, int projects)
    {
        PlanStore plans = new(paths.Plans);
        BoardStore board = new(paths.Board);
        List<WorkstreamSidecar> sidecars = [.. board.Read().Select(sidecar => sidecar with { LastSessionId = SyntheticDataFolder.SessionOf(sidecar.Key) })];
        List<Link> links = [];

        for (int project = 0; project < projects; project++)
        {
            PlaceTheCards(Path.Combine(paths.Projects, $"project-{project}", "project.md"));

            for (int index = 0; index < PerProject; index++)
            {
                string key = $"verifier-{project}-{index:00}";
                string subject = keys[(project * 25) + (index % 25)];
                int order = keys.Count + (project * PerProject) + index;

                plans.Write(key, new SessionPlan(order, $"Check {subject}", "#208DD7", Path.Combine(paths.Root, "holdouts", $"project-{project}"), [], null,
                    Start.AddMinutes(order).ToString("O"), "Check the build."));
                sidecars.Add(new WorkstreamSidecar(key, "Done", IsBlocked: false, IsArchived: index >= LivePerProject, ColorIsManual: false,
                    ReopenTomorrow: false, [], null, SyntheticDataFolder.SessionOf(key), Start, Start.AddMinutes(order))
                {
                    Role = WorkstreamRole.Verifier,
                });
                links.Add(new Link($"lk-{key}", LinkKind.ReportsBack, key, subject, Start.AddMinutes(order), Link.MadeOnTheBoard,
                    Output: Path.Combine(paths.Root, "holdouts", $"project-{project}", "results", $"{key}.md")));
            }

            WriteRecords(Path.Combine(paths.Projects, $"project-{project}", "work"));
        }

        board.Write(sidecars);
        LinkStateStore linksFile = new(Path.Combine(paths.Root, "links.json"));
        linksFile.Queue(links);
        linksFile.Flush();
        EndEveryRun(paths.Runs);
    }

    // A board in use has almost no run left open: without this, the first refresh records thousands of endings one by one.
    private static void EndEveryRun(string runs)
    {
        StringBuilder ends = new();

        foreach (SessionRun run in new RunLog(runs).Read().Where(run => !run.HasEnded))
        {
            ends.Append(JsonSerializer.Serialize(new RunEnd(run.Id, run.StartedUtc.AddMinutes(20), 0, SessionExitReason.ClosedCleanly),
                TheseusJson.Compact)).Append('\n');
        }

        File.AppendAllText(runs, ends.ToString());
    }

    // Each row names its card by key, as a project's rows do, so the cards are in the project; and it names a home repo.
    private static void PlaceTheCards(string projectFile) =>
        File.WriteAllText(projectFile, Regex.Replace(File.ReadAllText(projectFile), @"\| A workstream \| ([a-z0-9-]+) \|", "| $1 | $1 |")
                                       + "\n## Repos\n\n| Repo | Role |\n|---|---|\n| owner/home-repo | code |\n");

    private static void WriteRecords(string work)
    {
        string text = new StringBuilder().Insert(0, "A line of a record, naming no folder at all.\n", 80).ToString();

        foreach (string piece in Directory.EnumerateDirectories(work))
        {
            foreach (string name in RecordNames.Take(RecordsPerPiece))
            {
                File.WriteAllText(Path.Combine(piece, name), $"# {name}\n\n{text}");
            }
        }
    }
}
