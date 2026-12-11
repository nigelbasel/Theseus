using System.Globalization;
using System.Text.RegularExpressions;
using Theseus.Model.Primitives;
using Theseus.Model.Projects;

namespace Theseus.Infrastructure.Formats.Projects;

/// <summary>
/// Brings a project in from its project file. What the reader understands becomes the plan; every other line is kept
/// word for word beside what it was under.
/// </summary>
public sealed partial class ProjectMarkdownImport
{
    private readonly string[] _lines;
    private readonly ProjectFile _file;
    private readonly Dictionary<int, ProjectPhase> _phases;
    private readonly Dictionary<int, ProjectObjective> _objectives;
    private readonly Dictionary<int, ProjectCriterion> _criteria;
    private readonly List<string> _intro = [];
    private readonly List<Func<PlanSection>> _sections = [];
    private List<string> _sink;
    private PhaseDraft? _phase;
    private ObjectiveDraft? _objective;
    private bool _inHeader = true;
    private int _nextId = 1;

    /// <summary>Reads a project file's text.</summary>
    /// <param name="name">The project's name.</param>
    /// <param name="text">The text.</param>
    /// <exception cref="ProjectEditRefusedException">The text does not read.</exception>
    public ProjectMarkdownImport(string name, string text)
    {
        ProjectFileReading reading = ProjectFileReader.Read(name, text);
        _file = reading.File ?? throw new ProjectEditRefusedException(new ProjectRefusal(ProjectRefusalKind.DoesNotRead) { Text = reading.Reason });
        _lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        _phases = _file.Phases.ToDictionary(phase => phase.Line);
        _objectives = _file.Objectives.ToDictionary(objective => objective.Line);
        _criteria = _file.Objectives.SelectMany(objective => objective.Criteria).ToDictionary(criterion => criterion.Line);
        _sink = _intro;
        Walk();
    }

    /// <summary>The objectives marked Done in the file with a criterion not met, by number: their marks are not brought in.</summary>
    public IReadOnlyList<string> MarkedDoneWithOpenCriteria =>
        [.. _file.Objectives.Where(objective => objective.State == PlanState.Done && !objective.IsDone).Select(objective => objective.Number)];

    /// <summary>The project, under this id.</summary>
    public Project As(ProjectId id)
    {
        _nextId = 1;
        List<PlanSection> sections = [.. _sections.Select(section => section())];

        return new Project(new ProjectState(id, _file.Name, _file.Title)
        {
            Kit = _file.Kit,
            PrimaryBranch = _file.PrimaryBranch,
            BeforeKit = [.. _file.BeforeKit.Order(StringComparer.Ordinal)],
            Intro = Prose(_intro),
            Sections = sections,
            EarliestDate = _file.EarliestDate,
            NextId = _nextId,
        });
    }

    private void Walk()
    {
        bool inFence = false;

        for (int index = Array.FindIndex(_lines, line => line.Trim().Length > 0) + 1; index < _lines.Length; index++)
        {
            string line = _lines[index];

            if (line.TrimStart().StartsWith("```", StringComparison.Ordinal))
            {
                inFence = !inFence;
                _sink.Add(line);
            }
            else if (inFence)
            {
                _sink.Add(line);
            }
            else if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                index = OpenSection(index);
            }
            else if (line.StartsWith("### ", StringComparison.Ordinal))
            {
                OpenObjective(index);
            }
            else if (_phase is not null && line.StartsWith("**Exit gate:**", StringComparison.Ordinal))
            {
                while (index + 1 < _lines.Length && ContinuesGate(_lines[index + 1]))
                {
                    index++;
                }
            }
            else if (_objective is { IsClosed: false } objective)
            {
                index = ReadObjectiveLine(objective, index);
            }
            else if (!_inHeader || !HeaderLine().IsMatch(line))
            {
                _sink.Add(line);
            }
        }
    }

    private int OpenSection(int index)
    {
        string line = _lines[index].TrimEnd();
        _inHeader = false;
        _phase = null;
        _objective = null;
        _sink = [];
        List<string> lines = _sink;

        if (line == "## Rounds")
        {
            while (!_lines[index + 1].TrimStart().StartsWith('|'))
            {
                index++;
            }

            while (index + 1 < _lines.Length && _lines[index + 1].TrimStart().StartsWith('|'))
            {
                index++;
            }

            _sections.Add(() => new Rounds([.. _file.RoundsTable.Select(round =>
                new PlanRound(round.Number, round.Name, round.Began!.Value, round.Why, round.By))]) { After = Prose(lines) });
        }
        else if (line == "## Decisions")
        {
            _sections.Add(() => DecisionsIn(lines));
        }
        else if (_phases.TryGetValue(index + 1, out ProjectPhase? phase))
        {
            PhaseDraft draft = new(phase, lines);
            _phase = draft;
            _sections.Add(() => Built(draft));
        }
        else
        {
            string heading = line["## ".Length..].Trim();
            _sections.Add(() => new Note(heading, Prose(lines)));
        }

        return index;
    }

    private void OpenObjective(int index)
    {
        if (_phase is not null && _objectives.TryGetValue(index + 1, out ProjectObjective? found))
        {
            _objective = new ObjectiveDraft(found);
            _phase.Objectives.Add(_objective);
            _sink = _objective.Intro;

            return;
        }

        if (_objective is not null)
        {
            _objective.IsClosed = true;
            _sink = _objective.Outro;
        }

        _sink.Add(_lines[index]);
    }

    private int ReadObjectiveLine(ObjectiveDraft objective, int index)
    {
        string line = _lines[index];

        if (_criteria.TryGetValue(index + 1, out ProjectCriterion? criterion))
        {
            CriterionDraft draft = new(criterion);
            objective.Criteria.Add(draft);
            _sink = draft.After;

            while (index + 1 < _lines.Length && Continues(_lines[index + 1]))
            {
                index++;
                string note = _lines[index].Trim();

                if (note.StartsWith(ProjectCriterion.EvidenceLabel, StringComparison.Ordinal))
                {
                    draft.Evidence.Add(note[ProjectCriterion.EvidenceLabel.Length..].Trim());
                }
            }
        }
        else if (line.StartsWith("**Pipeline:**", StringComparison.Ordinal))
        {
            _sink = objective.Outro;
        }
        else if (line.TrimStart().StartsWith('|'))
        {
            _sink = objective.Outro;

            while (index + 1 < _lines.Length && _lines[index + 1].TrimStart().StartsWith('|'))
            {
                index++;
            }
        }
        else if (line.StartsWith("**Duty:**", StringComparison.Ordinal))
        {
            objective.Duties.Add(line.TrimEnd());
        }
        else if (!line.StartsWith("**Round:**", StringComparison.Ordinal))
        {
            _sink.Add(line);
        }

        return index;
    }

    private Phase Built(PhaseDraft draft) => new(NewId("p"), draft.Read.Number, draft.Read.Name)
    {
        IsLater = draft.Read.State == PlanState.Later,
        ExitGate = draft.Read.ExitGate,
        Intro = Prose(draft.Intro),
        Objectives = [.. draft.Objectives.Select(Built)],
    };

    private Objective Built(ObjectiveDraft draft) => new(NewId("o"), draft.Read.Number, draft.Read.Title)
    {
        IsLater = draft.Read.State == PlanState.Later,
        Round = draft.Read.Round,
        Pipelines = draft.Read.Pipelines,
        Intro = Prose(draft.Intro),
        Criteria = [.. draft.Criteria.Select(criterion => new Criterion(NewId("c"), criterion.Read.Text)
        {
            IsMet = criterion.Read.IsTicked,
            Evidence = criterion.Evidence.Count == 0 ? null : string.Join("; ", criterion.Evidence),
            Waiting = criterion.Read.Waiting?.Line[CriterionWaiting.Label.Length..].Trim(),
            After = Prose(criterion.After),
        })],
        Members = [.. draft.Read.Workstreams.Select(row => new Member(NewId("m"), row.Workstream, row.Slug, row.Branch, row.Repos) { What = row.What })],
        Duties = draft.Duties,
        Outro = Prose(draft.Outro),
    };

    private static Decisions DecisionsIn(List<string> lines)
    {
        int header = lines.FindIndex(line => Cells(line) is ["Date", "Decision", "By"]);

        if (header < 0 || header + 1 >= lines.Count || !Separator().IsMatch(lines[header + 1].Trim()))
        {
            return new Decisions([]) { Before = Prose(lines) };
        }

        List<string> rows = [.. lines.Skip(header + 2).TakeWhile(line => line.TrimStart().StartsWith('|'))];

        return new Decisions([.. rows.Select(DecisionIn)])
        {
            Before = Prose(lines.Take(header)),
            After = Prose(lines.Skip(header + 2 + rows.Count)),
        };
    }

    private static Decision DecisionIn(string row) => Cells(row) is [string date, string text, string by]
        ? new Decision(date, text, by)
        : new Decision(Cells(row)[0], row, string.Empty) { AsWritten = row };

    private static string[] Cells(string line)
    {
        string trimmed = line.Trim();

        return trimmed is ['|', .. string inside, '|'] ? [.. inside.Split('|').Select(cell => cell.Trim())] : [trimmed.Trim('|').Trim()];
    }

    // As the reader reads a criterion's continuation, so both stop at the same line.
    private static bool Continues(string line) =>
        line.Length > 0 && char.IsWhiteSpace(line[0]) && line.Trim().Length > 0 && !Box().IsMatch(line);

    // As the reader reads an exit gate's continuation.
    private static bool ContinuesGate(string line)
    {
        string trimmed = line.Trim();

        return trimmed.Length > 0 && !trimmed.StartsWith('#') && !trimmed.StartsWith('|') && !trimmed.StartsWith("- ", StringComparison.Ordinal)
               && !trimmed.StartsWith("**", StringComparison.Ordinal) && !trimmed.StartsWith("```", StringComparison.Ordinal);
    }

    private string NewId(string kind) => string.Create(CultureInfo.InvariantCulture, $"{kind}{_nextId++}");

    private static string Prose(IEnumerable<string> lines)
    {
        List<string> kept = [.. lines.SkipWhile(string.IsNullOrWhiteSpace)];

        while (kept.Count > 0 && string.IsNullOrWhiteSpace(kept[^1]))
        {
            kept.RemoveAt(kept.Count - 1);
        }

        return string.Join('\n', kept);
    }

    [GeneratedRegex(@"^\*\*(Kit|Primary branch|Before method-v0\.2):\*\*")]
    private static partial Regex HeaderLine();

    [GeneratedRegex(@"^[ \t]*- \[( |x|X)\] (.*)$")]
    private static partial Regex Box();

    [GeneratedRegex(@"^\|(\s*:?-+:?\s*\|)+$")]
    private static partial Regex Separator();

    private sealed record PhaseDraft(ProjectPhase Read, List<string> Intro)
    {
        public List<ObjectiveDraft> Objectives { get; } = [];
    }

    private sealed class ObjectiveDraft(ProjectObjective read)
    {
        public ProjectObjective Read { get; } = read;

        public bool IsClosed { get; set; }

        public List<string> Intro { get; } = [];

        public List<CriterionDraft> Criteria { get; } = [];

        public List<string> Duties { get; } = [];

        public List<string> Outro { get; } = [];
    }

    private sealed class CriterionDraft(ProjectCriterion read)
    {
        public ProjectCriterion Read { get; } = read;

        public List<string> Evidence { get; } = [];

        public List<string> After { get; } = [];
    }
}
