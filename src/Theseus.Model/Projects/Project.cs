using System.Globalization;
using Theseus.Model.Domain;
using Theseus.Model.Primitives;
using Theseus.Model.Settings;

namespace Theseus.Model.Projects;

/// <summary>A project's plan, and the one way to change it: each change checks its rule, and is made or refused.</summary>
public sealed class Project
{
    /// <summary>The line an objective has in place of criteria not yet written.</summary>
    public const string CriteriaPlaceholder = "[criteria to be written]";

    /// <summary>Who makes a change when no one says: the owner, on the board.</summary>
    public const string Owner = "owner";

    /// <summary>How the decision that records an answer to an ask starts, so the same question is not set again.</summary>
    public const string AnsweredPrefix = "Answered: ";

    private string _by = Owner;
    private DateTimeOffset _at;

    /// <summary>A project as kept.</summary>
    public Project(ProjectState state) => State = state ?? throw new ArgumentNullException(nameof(state));

    /// <summary>Everything kept about it.</summary>
    public ProjectState State { get; private set; }

    /// <summary>Its id.</summary>
    public ProjectId Id => State.Id;

    /// <summary>Its name: its home folder's.</summary>
    public string Name => State.Name;

    /// <summary>Its phases, in order.</summary>
    public IReadOnlyList<Phase> Phases => [.. State.Sections.OfType<Phase>()];

    /// <summary>Its objectives, in order.</summary>
    public IReadOnlyList<Objective> Objectives => [.. Phases.SelectMany(phase => phase.Objectives)];

    /// <summary>Its rounds of requirements; none while there has been only the first.</summary>
    public IReadOnlyList<PlanRound> Rounds => [.. State.Sections.OfType<Rounds>().SelectMany(rounds => rounds.All)];

    /// <summary>Its decisions, in order.</summary>
    public IReadOnlyList<Decision> Decisions => [.. State.Sections.OfType<Decisions>().SelectMany(decisions => decisions.All)];

    /// <summary>The day of its first dated decision.</summary>
    public DateOnly? FirstDecision => Decisions.Select(decision => Date(decision.Date)).FirstOrDefault(date => date is not null);

    /// <summary>Says when the changes that follow are made, and who makes them unless one says otherwise.</summary>
    public void Begin(string by, DateTimeOffset at) => (_by, _at) = (by, at);

    /// <summary>Says who makes the changes that follow.</summary>
    public void MadeBy(string who) => _by = who;

    /// <summary>Adds an entry to its history.</summary>
    public void Record(ProjectChangeKind kind, string subject) =>
        State = State with { History = [.. State.History, new HistoryEntry(_at, _by, kind, subject)] };

    /// <summary>Takes the name of the home folder it is in now.</summary>
    public void MovedTo(string home) => State = State with { Name = home };

    /// <summary>Gives it a new title. Refused when its title is no longer the one shown.</summary>
    public void SetTitle(string shown, string title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ProjectEditRefusedException("a project needs a title");
        }

        if (!string.Equals(State.Title, shown, StringComparison.Ordinal))
        {
            throw new ProjectEditRefusedException($"the project's title is now \"{State.Title}\", not \"{shown}\": it changed since this was opened");
        }

        State = State with { Title = OneLine(title, "a project's title") };
        Record(ProjectChangeKind.Renamed, State.Title);
    }

    /// <summary>
    /// Ticks a criterion with its evidence, or unticks it, taking its evidence away. Refused without evidence for a tick, and
    /// when the criterion at that place no longer reads as shown.
    /// </summary>
    /// <param name="objective">Its objective, by number.</param>
    /// <param name="index">Its place there, from 0.</param>
    /// <param name="shown">Its text as the caller saw it.</param>
    /// <param name="ticked">Whether to tick it.</param>
    /// <param name="evidence">What shows it is met.</param>
    public ProjectDecision<CriterionTick> TickCriterion(string objective, int index, string shown, bool ticked, string? evidence)
    {
        if (ticked && string.IsNullOrWhiteSpace(evidence))
        {
            return new ProjectDecision<CriterionTick>(new ProjectRefusal(ProjectRefusalKind.NeedsEvidence));
        }

        if (CriterionAsShown(objective, index, shown) is { } refusal)
        {
            return new ProjectDecision<CriterionTick>(refusal);
        }

        CriterionTick tick = new(objective, index, shown, ticked, ticked ? OneLine(evidence, "a note") : null);
        Change(objective, each => each.With(index, each.Criteria[index] with { IsMet = ticked, Evidence = tick.Evidence }));
        Record(ticked ? ProjectChangeKind.CriterionMet : ProjectChangeKind.CriterionReopened, Place(objective, index));

        return new ProjectDecision<CriterionTick>(tick);
    }

    /// <summary>
    /// Adds an objective to a phase, at its end or after one of its objectives. Refused for a phase or objective the project
    /// does not have, an objective of another phase, and waiting entries that are not waits on work, one per criterion.
    /// </summary>
    /// <param name="phase">The phase, by number.</param>
    /// <param name="title">Its title.</param>
    /// <param name="criteria">Its criteria.</param>
    /// <param name="waiting">What each criterion waits on, <c>work: &lt;what&gt;</c> or blank, in the same order.</param>
    /// <param name="after">The objective it follows, by number; null for the end of the phase.</param>
    /// <param name="pipeline">Its pipeline; still to be chosen when null.</param>
    /// <param name="state">Later to put it off; every other state is worked out.</param>
    public ProjectDecision<ObjectiveAddition> AddObjective(int phase, string title, IReadOnlyList<string> criteria,
        IReadOnlyList<string>? waiting = null, string? after = null, PipelineKind? pipeline = null, PlanState? state = null)
    {
        ArgumentNullException.ThrowIfNull(criteria);

        if (Waits(criteria, waiting ?? [], out IReadOnlyList<CriterionWaiting?> waits) is { } refused)
        {
            return new ProjectDecision<ObjectiveAddition>(refused);
        }

        if (Phases.FirstOrDefault(each => each.Number == phase) is not { } section)
        {
            return new ProjectDecision<ObjectiveAddition>(new ProjectRefusal(ProjectRefusalKind.NoSuchPhase) { Phase = phase });
        }

        if (after is not null && ObjectiveNumbered(after) is null)
        {
            return new ProjectDecision<ObjectiveAddition>(new ProjectRefusal(ProjectRefusalKind.NoSuchObjective) { Objective = after });
        }

        if (after is not null && !section.Objectives.Any(each => each.Number == after))
        {
            return new ProjectDecision<ObjectiveAddition>(new ProjectRefusal(ProjectRefusalKind.NotInPhase) { Objective = after, Phase = phase });
        }

        string named = OneLine(title, "an objective's title");
        IReadOnlyList<Criterion> written = NewCriteria(criteria, waits);
        int minor = after is null
            ? section.Objectives.Select(each => each.Minor).DefaultIfEmpty().Max()
            : section.Objectives.First(each => each.Number == after).Minor;
        ObjectiveMoves moves = new(section, after is null ? int.MaxValue : minor);
        ChangeSections(moves.In);

        Objective added = new(NewId("o"), string.Create(CultureInfo.InvariantCulture, $"{phase}.{minor + 1}"), named)
        {
            IsLater = state is null ? section.IsLater : state == PlanState.Later,
            Pipelines = pipeline is { } chosen ? [chosen] : [],
            Criteria = written,
        };
        ChangePhase(phase, each =>
        {
            List<Objective> objectives = [.. each.Objectives];
            objectives.Insert(after is null ? objectives.Count : objectives.FindIndex(one => one.Number == after) + 1, added);

            return each with { Objectives = objectives };
        });
        Record(ProjectChangeKind.ObjectiveAdded, added.Number);

        return new ProjectDecision<ObjectiveAddition>(new ObjectiveAddition(phase, title, criteria, waits)
        {
            After = after,
            Pipeline = pipeline,
            State = state,
            Number = added.Number,
            Moved = moves.Described,
        });
    }

    /// <summary>Gives an objective a new title. Refused when its title is no longer the one shown.</summary>
    public void RenameObjective(string objective, string shown, string title)
    {
        Objective found = Required(objective);

        if (!string.Equals(found.Title, shown, StringComparison.Ordinal))
        {
            throw new ProjectEditRefusedException($"objective {objective} is now \"{found.Title}\", not \"{shown}\"; it is shown again as the project has it");
        }

        string named = OneLine(title, "an objective's title");
        Change(objective, each => each with { Title = named });
        Record(ProjectChangeKind.ObjectiveRenamed, objective);
    }

    /// <summary>
    /// Adds criteria to an objective, unticked. Refused for none, an objective the project does not have, a criterion the
    /// objective would have twice, and waiting entries that are not waits on work, one per criterion.
    /// </summary>
    /// <param name="objective">The objective, by number.</param>
    /// <param name="criteria">The criteria.</param>
    /// <param name="waiting">What each criterion waits on, <c>work: &lt;what&gt;</c> or blank, in the same order.</param>
    public ProjectDecision<CriteriaAddition> SetCriteria(string objective, IReadOnlyList<string> criteria, IReadOnlyList<string>? waiting = null)
    {
        ArgumentNullException.ThrowIfNull(criteria);

        if (criteria.Count == 0)
        {
            return new ProjectDecision<CriteriaAddition>(new ProjectRefusal(ProjectRefusalKind.NoCriteria));
        }

        if (Waits(criteria, waiting ?? [], out IReadOnlyList<CriterionWaiting?> waits) is { } refused)
        {
            return new ProjectDecision<CriteriaAddition>(refused);
        }

        if (ObjectiveNumbered(objective) is not { } found)
        {
            return new ProjectDecision<CriteriaAddition>(new ProjectRefusal(ProjectRefusalKind.NoSuchObjective) { Objective = objective });
        }

        List<string> clean = [.. criteria.Select(criterion => criterion.Trim())];

        if (clean.FirstOrDefault(criterion => found.Criteria.Any(each => each.Text == criterion) || clean.Count(each => each == criterion) > 1)
            is { } twice)
        {
            return new ProjectDecision<CriteriaAddition>(new ProjectRefusal(ProjectRefusalKind.CriterionTwice) { Objective = objective, Text = twice });
        }

        IReadOnlyList<Criterion> written = NewCriteria([.. clean.Select(criterion => OneLine(criterion, "a criterion"))], waits);
        Change(objective, each => each.WithCriteriaAdded(written));
        Record(ProjectChangeKind.CriteriaAdded, objective);

        return new ProjectDecision<CriteriaAddition>(new CriteriaAddition(objective, criteria, waits) { First = found.Criteria.Count });
    }

    /// <summary>Records a new round of requirements. Refused when it names no objective, or one the project does not have.</summary>
    /// <param name="round">The round.</param>
    public ProjectDecision<RoundRecord> RecordRound(RoundRecord round)
    {
        ArgumentNullException.ThrowIfNull(round);

        if (round.Objectives.Count == 0)
        {
            return new ProjectDecision<RoundRecord>(new ProjectRefusal(ProjectRefusalKind.NoObjectivesNamed));
        }

        if (round.Objectives.FirstOrDefault(named => ObjectiveNumbered(named) is null) is { } missing)
        {
            return new ProjectDecision<RoundRecord>(new ProjectRefusal(ProjectRefusalKind.NoSuchObjective) { Objective = missing });
        }

        string name = Cell(round.Name, "a round's name");
        string why = Cell(round.Why, "why the requirements changed");
        string by = Cell(round.By, "who changed them");

        if (State.Sections.OfType<Rounds>().FirstOrDefault() is not { } rounds)
        {
            PlanRound first = new(1, "Round 1", FirstDecision ?? State.EarliestDate ?? round.Began, "The first requirements", by);
            List<PlanSection> sections = [.. State.Sections];
            rounds = new Rounds([first]);
            sections.Insert(RoundsPlace(sections), rounds);
            State = State with { Sections = sections };
        }

        int number = rounds.All.Count + 1;
        Replace(rounds, rounds with { All = [.. rounds.All, new PlanRound(number, name, round.Began, why, by)] });

        foreach (string objective in round.Objectives)
        {
            Change(objective, each => each with { Round = number });
        }

        Record(ProjectChangeKind.RoundBegan, name);

        return new ProjectDecision<RoundRecord>(round with { Number = number });
    }

    /// <summary>
    /// Says what a criterion waits on: the owner or someone named, asked a question with its answers; work, saying what; or
    /// no one. Refused for a whom that cannot be kept, work without what, a criterion that no longer reads as shown or is
    /// ticked, a question that cannot be asked, and one the owner has already answered.
    /// </summary>
    /// <param name="objective">Its objective, by number.</param>
    /// <param name="index">Its place there, from 0.</param>
    /// <param name="shown">Its text as the caller saw it.</param>
    /// <param name="ask">Whom it waits on and for what.</param>
    public ProjectDecision<WaitingChange> SetWaiting(string objective, int index, string shown, WaitingRequest ask)
    {
        ArgumentNullException.ThrowIfNull(ask);

        string? who = ask.Who;

        if (!WaitingAsk.IsWritableWho(who) || (who == "work" && ask.What is null))
        {
            return new ProjectDecision<WaitingChange>(new ProjectRefusal(ProjectRefusalKind.NotAWho));
        }

        if (CriterionAsShown(objective, index, shown) is { } changed)
        {
            return new ProjectDecision<WaitingChange>(changed);
        }

        if (who != "none" && Required(objective).Criteria[index].IsMet)
        {
            return new ProjectDecision<WaitingChange>(new ProjectRefusal(ProjectRefusalKind.Ticked) { Objective = objective, Criterion = index + 1 });
        }

        if (!ask.IsOnAPerson)
        {
            return Waiting(new WaitingChange(objective, index, shown, who!, ask.What));
        }

        if (!ask.IsAskable)
        {
            return new ProjectDecision<WaitingChange>(new ProjectRefusal(ProjectRefusalKind.NotAQuestion));
        }

        return AnswerTo(ask.Question!) is { } answer
            ? new ProjectDecision<WaitingChange>(new ProjectRefusal(ProjectRefusalKind.AlreadyAnswered) { Text = ask.Question, Answer = answer })
            : Waiting(new WaitingChange(objective, index, shown, who!, WaitingAsk.Words(ask.Question!, ask.Options, null)));
    }

    /// <summary>Takes the asks off their criteria, keeping each criterion's other asks.</summary>
    public void ClearAsks(IEnumerable<WaitCriterion> criteria) => ReplaceAsks(criteria, _ => null);

    /// <summary>Holds the asks for a later phase, keeping their question and options.</summary>
    public void HoldAsks(IEnumerable<WaitCriterion> criteria, int phase) =>
        ReplaceAsks(criteria, criterion => (new WaitingAsk(criterion.IsOwnerAsk, criterion.Ask) { On = criterion.On }).Later(phase));

    /// <summary>Moves the asks to <paramref name="who"/>, or back to the owner when it is null, each in its criterion's own words.</summary>
    /// <param name="criteria">The criteria and asks to move.</param>
    /// <param name="who">Whom they wait on now, or null for the owner; refused unless <see cref="WaitingAsk.IsWritableWho"/>.</param>
    public void ReassignAsks(IEnumerable<WaitCriterion> criteria, string? who)
    {
        if (!string.IsNullOrWhiteSpace(who) && !WaitingAsk.IsWritableWho(who))
        {
            throw new ProjectEditRefusedException(
                $"\"{who}\" cannot be written as whom a criterion waits on: at most {WaitingAsk.LongestWho} characters, no colon or semicolon");
        }

        ReplaceAsks(criteria, criterion => string.IsNullOrWhiteSpace(who)
            ? new WaitingAsk(true, criterion.Asked)
            : new WaitingAsk(false, criterion.Asked) { On = who.Trim() });
    }

    /// <summary>
    /// Changes the plan's shape: moves, merges or removes an objective or a criterion, renumbering what follows, and
    /// records the change as a decision row dated <paramref name="date"/>. Refused as the change says.
    /// </summary>
    public ProjectDecision<PlanReshape> Reshape(IPlanReshaping change, DateOnly date)
    {
        ArgumentNullException.ThrowIfNull(change);

        ProjectDecision<PlanReshape> decided = change.Decide(this);

        if (decided.Change is { } reshape)
        {
            State = State with { Sections = reshape.Sections };
            Record(reshape.Kind, reshape.Subject);
            RecordDecision(date, reshape.Decision, _by);
        }

        return decided;
    }

    /// <summary>Records a dated decision.</summary>
    public void RecordDecision(DateOnly date, string decision, string by)
    {
        Decision added = new(date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), Cell(decision, "a decision"), Cell(by, "who decided"));

        if (State.Sections.OfType<Decisions>().FirstOrDefault() is { } decisions)
        {
            Replace(decisions, decisions with { All = [.. decisions.All, added] });
        }
        else
        {
            State = State with { Sections = [.. State.Sections, new Decisions([added])] };
        }

        Record(ProjectChangeKind.DecisionRecorded, added.Text);
    }

    /// <summary>Adds a card to an objective. Refused for a records folder the project already has.</summary>
    public void AddMember(string objective, ProjectWorkstreamRow row)
    {
        ArgumentNullException.ThrowIfNull(row);

        if (Objectives.SelectMany(each => each.Members).FirstOrDefault(each => Same(each.Slug, row.Slug)) is { } taken)
        {
            throw new ProjectEditRefusedException($"the slug {row.Slug} is already in {Name}, for {taken.Card}");
        }

        if (!ProjectMembership.IsSlug(row.Slug))
        {
            throw new ProjectEditRefusedException($"slug '{row.Slug}' is not lower-case letters, digits and hyphens");
        }

        Required(objective);
        Member added = new(NewId("m"), Cell(row.Workstream, "a card"), row.Slug, Cell(row.Branch, "a branch"), Cell(row.Repos, "the repos"))
        {
            What = string.IsNullOrWhiteSpace(row.What) ? null : Cell(row.What, "what it does"),
        };
        Change(objective, each => each with { Members = [.. each.Members, added] });
        Record(ProjectChangeKind.MemberAdded, added.Card);
    }

    /// <summary>Removes a card from every objective. Refused when it is on none.</summary>
    public void RemoveMember(string card)
    {
        if (TakeMembers([card]).Count == 0)
        {
            throw new ProjectEditRefusedException($"{card} is not in {Name}");
        }
    }

    /// <summary>Takes these cards out, and returns what <see cref="PutBackMembers"/> needs; a card that is not there is passed over.</summary>
    public IReadOnlyList<ClearedRow> TakeMembers(IReadOnlyCollection<string> cards)
    {
        ArgumentNullException.ThrowIfNull(cards);

        List<ClearedRow> taken = [];

        foreach (Objective objective in Objectives)
        {
            string? above = null;

            foreach (Member member in objective.Members)
            {
                if (cards.Contains(member.Card, StringComparer.OrdinalIgnoreCase))
                {
                    taken.Add(new ClearedRow(member.Card, objective.Number, member.Slug,
                        $"| {member.Card} | {member.Slug} | {member.Branch} | {member.Repos} | {member.What} |", above));
                }

                above = member.Slug;
            }

            Change(objective.Number, each => each with
            {
                Members = [.. each.Members.Where(member => !cards.Contains(member.Card, StringComparer.OrdinalIgnoreCase))],
            });
        }

        foreach (string card in taken.Select(row => row.Card).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            Record(ProjectChangeKind.MemberRemoved, card);
        }

        return taken;
    }

    /// <summary>
    /// Puts cards back, in the order taken: each after the one that was above it, or last when that one has gone. A card
    /// whose records folder the project has again is left as it is.
    /// </summary>
    public void PutBackMembers(IReadOnlyList<ClearedRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        foreach (ClearedRow row in rows)
        {
            Required(row.Objective);

            if (Objectives.Any(each => each.Members.Any(member => Same(member.Slug, row.Slug))))
            {
                continue;
            }

            string[] cells = [.. row.Text.Split('|').Select(cell => cell.Trim())];
            Member back = new(NewId("m"), row.Card, row.Slug, cells[3], cells[4])
            {
                What = cells.ElementAtOrDefault(5) is { Length: > 0 } what ? what : null,
            };
            Change(row.Objective, each =>
            {
                List<Member> members = [.. each.Members];
                int above = members.FindIndex(member => Same(member.Slug, row.After));
                members.Insert(row.After is null ? 0 : above < 0 ? members.Count : above + 1, back);

                return each with { Members = members };
            });
            Record(ProjectChangeKind.MemberAdded, back.Card);
        }
    }

    /// <summary>Says which duties each objective's cards have, by the objective's number; whether any changed.</summary>
    public bool SetDuties(IReadOnlyDictionary<string, IReadOnlyList<string>> byObjective)
    {
        ArgumentNullException.ThrowIfNull(byObjective);

        bool changed = false;

        foreach (Objective objective in Objectives)
        {
            IReadOnlyList<string> duties = byObjective.GetValueOrDefault(objective.Number) ?? [];

            if (!duties.SequenceEqual(objective.Duties, StringComparer.Ordinal))
            {
                Change(objective.Number, each => each with { Duties = duties });
                changed = true;
            }
        }

        return changed;
    }

    private ProjectDecision<WaitingChange> Waiting(WaitingChange change)
    {
        string? note = change.Note is { } said ? OneLine(said, "a note") : null;
        Change(change.Objective, each => each.With(change.Index, each.Criteria[change.Index] with { Waiting = note }));
        Record(ProjectChangeKind.WaitingChanged, Place(change.Objective, change.Index));

        return new ProjectDecision<WaitingChange>(change);
    }

    private void ReplaceAsks(IEnumerable<WaitCriterion> criteria, Func<WaitCriterion, WaitingAsk?> replace)
    {
        ArgumentNullException.ThrowIfNull(criteria);

        foreach (WaitCriterion criterion in criteria)
        {
            Criterion? found = Required(criterion.Objective).Criteria.ElementAtOrDefault(criterion.Index);
            List<WaitingAsk> asks = found?.Wait?.Asks.ToList() ?? [];
            int at = asks.FindIndex(criterion.Is);

            if (at < 0 || !string.Equals(found!.Text, criterion.Text, StringComparison.Ordinal))
            {
                throw new ProjectEditRefusedException($"criterion {criterion.Index + 1} of objective {criterion.Objective} no longer waits on \"{criterion.Ask}\"");
            }

            asks.RemoveAt(at);

            if (replace(criterion) is { } replacement)
            {
                asks.Insert(at, replacement);
            }

            Change(criterion.Objective, each => each.With(criterion.Index, found with { Waiting = CriterionWaiting.Join(asks) }));
            Record(ProjectChangeKind.WaitingChanged, Place(criterion.Objective, criterion.Index));
        }
    }

    private void Change(string objective, Func<Objective, Objective> change) => ChangeSections(section => section is Phase phase
        ? phase with { Objectives = [.. phase.Objectives.Select(each => each.Number == objective ? change(each) : each)] }
        : section);

    private void ChangePhase(int number, Func<Phase, Phase> change) =>
        ChangeSections(section => section is Phase phase && phase.Number == number ? change(phase) : section);

    private void Replace(PlanSection before, PlanSection after) => ChangeSections(section => ReferenceEquals(section, before) ? after : section);

    private void ChangeSections(Func<PlanSection, PlanSection> change) => State = State with { Sections = [.. State.Sections.Select(change)] };

    private string NewId(string kind)
    {
        string id = string.Create(CultureInfo.InvariantCulture, $"{kind}{State.NextId}");
        State = State with { NextId = State.NextId + 1 };

        return id;
    }

    private IReadOnlyList<Criterion> NewCriteria(IReadOnlyList<string> criteria, IReadOnlyList<CriterionWaiting?> waits) =>
        [.. criteria.Select((text, at) => (Text: text, Wait: waits.ElementAtOrDefault(at)))
            .Where(each => each.Text.Trim().Length > 0)
            .Select(each => new Criterion(NewId("c"), OneLine(each.Text, "a criterion"))
            {
                Waiting = each.Wait?.Line[CriterionWaiting.Label.Length..].Trim(),
            })];

    private Objective? ObjectiveNumbered(string number) => Objectives.FirstOrDefault(objective => objective.Number == number);

    private Objective Required(string number) =>
        ObjectiveNumbered(number) ?? throw new ProjectEditRefusedException($"there is no objective {number}");

    private ProjectRefusal? CriterionAsShown(string objective, int index, string shown)
    {
        if (ObjectiveNumbered(objective) is not { } found)
        {
            return new ProjectRefusal(ProjectRefusalKind.NoSuchObjective) { Objective = objective };
        }

        return index >= 0 && index < found.Criteria.Count && string.Equals(found.Criteria[index].Text, shown, StringComparison.Ordinal)
            ? null
            : new ProjectRefusal(ProjectRefusalKind.ChangedSince) { Objective = objective, Criterion = index + 1, Text = shown };
    }

    // A criterion written with others may wait on work only: a person is asked through SetWaiting, with the question and its
    // answers.
    private static ProjectRefusal? Waits(IReadOnlyList<string> criteria, IReadOnlyList<string> waiting, out IReadOnlyList<CriterionWaiting?> waits)
    {
        waits = [];

        if (waiting.Count > criteria.Count)
        {
            return new ProjectRefusal(ProjectRefusalKind.MoreWaitsThanCriteria);
        }

        List<CriterionWaiting?> read = [];

        foreach (string entry in waiting.Select(each => each.Trim()))
        {
            if (entry.Length == 0)
            {
                read.Add(null);

                continue;
            }

            if (CriterionWaiting.Parse($"{CriterionWaiting.Label} {entry}") is not { } wait)
            {
                return new ProjectRefusal(ProjectRefusalKind.NotAWait) { Text = entry };
            }

            if (wait.OwnerAsks.Count > 0)
            {
                return new ProjectRefusal(ProjectRefusalKind.WaitsOnAPerson) { Text = entry };
            }

            read.Add(wait);
        }

        waits = read;

        return null;
    }

    // The owner's answer to a question, from the decision the answer on the board records, or null when it has none.
    private string? AnswerTo(string question)
    {
        string answered = $"{AnsweredPrefix}{question} → ";

        return Decisions.Select(decision => decision.AsWritten ?? decision.Text)
            .Select(text => text.IndexOf(answered, StringComparison.OrdinalIgnoreCase) is int at and >= 0 ? text[(at + answered.Length)..] : null)
            .OfType<string>().Select(rest => rest.Split('|')[0].Trim()).FirstOrDefault();
    }

    private static int RoundsPlace(List<PlanSection> sections)
    {
        int criteria = sections.FindIndex(section => section is Note { Heading: "Acceptance criteria" });
        int phase = sections.FindIndex(section => section is Phase);

        return criteria >= 0 ? criteria + 1 : phase < 0 ? sections.Count : phase;
    }

    private static string Place(string objective, int index) => string.Create(CultureInfo.InvariantCulture, $"{objective} #{index + 1}");

    private static DateOnly? Date(string text) =>
        DateOnly.TryParseExact(text.Trim().Trim('`'), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date) ? date : null;

    private static bool Same(string? one, string? other) => string.Equals(one, other, StringComparison.OrdinalIgnoreCase);

    private static string Cell(string? text, string what) => OneLine(text, what).Replace('|', '/');

    private static string OneLine(string? text, string what)
    {
        string clean = (text ?? string.Empty).Trim();

        return clean.Length > 0 && clean.IndexOfAny(['\n', '\r']) < 0 ? clean : throw new ProjectEditRefusedException($"{what} must be one line of text");
    }
}
