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
    public ProjectState State { get; internal set; }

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

    /// <summary>Who makes the changes now being made.</summary>
    internal string By => _by;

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
    public ProjectDecision<RoundRecord> RecordRound(RoundRecord round) => new PlanRecords(this).Round(round);

    /// <summary>
    /// Says what a criterion waits on: the owner or someone named, asked a question with its answers; work, saying what; or
    /// no one. Refused for a whom that cannot be kept, work without what, a criterion that no longer reads as shown or is
    /// ticked, a question that cannot be asked, and one the owner has already answered.
    /// </summary>
    /// <param name="objective">Its objective, by number.</param>
    /// <param name="index">Its place there, from 0.</param>
    /// <param name="shown">Its text as the caller saw it.</param>
    /// <param name="ask">Whom it waits on and for what.</param>
    public ProjectDecision<WaitingChange> SetWaiting(string objective, int index, string shown, WaitingRequest ask) =>
        new CriterionAsks(this).Set(objective, index, shown, ask);

    /// <summary>Takes the asks off their criteria, keeping each criterion's other asks.</summary>
    public void ClearAsks(IEnumerable<WaitCriterion> criteria) => new CriterionAsks(this).Replace(criteria, _ => null);

    /// <summary>Holds the asks for a later phase, keeping their question and options.</summary>
    public void HoldAsks(IEnumerable<WaitCriterion> criteria, int phase) => new CriterionAsks(this).Hold(criteria, phase);

    /// <summary>Moves the asks to <paramref name="who"/>, or back to the owner when it is null, each in its criterion's own words.</summary>
    /// <param name="criteria">The criteria and asks to move.</param>
    /// <param name="who">Whom they wait on now, or null for the owner; refused unless <see cref="WaitingAsk.IsWritableWho"/>.</param>
    public void ReassignAsks(IEnumerable<WaitCriterion> criteria, string? who) => new CriterionAsks(this).Reassign(criteria, who);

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
    public void RecordDecision(DateOnly date, string decision, string by) => new PlanRecords(this).Decision(date, decision, by);

    /// <summary>Adds a card to an objective. Refused for a records folder the project already has.</summary>
    public void AddMember(string objective, ProjectWorkstreamRow row) => new ObjectiveMembers(this).Add(objective, row);

    /// <summary>Removes a card from every objective. Refused when it is on none.</summary>
    public void RemoveMember(string card) => new ObjectiveMembers(this).Remove(card);

    /// <summary>Takes these cards out, and returns what <see cref="PutBackMembers"/> needs; a card that is not there is passed over.</summary>
    public IReadOnlyList<ClearedRow> TakeMembers(IReadOnlyCollection<string> cards) => new ObjectiveMembers(this).Take(cards);

    /// <summary>
    /// Puts cards back, in the order taken: each after the one that was above it, or last when that one has gone. A card
    /// whose records folder the project has again is left as it is.
    /// </summary>
    public void PutBackMembers(IReadOnlyList<ClearedRow> rows) => new ObjectiveMembers(this).PutBack(rows);

    /// <summary>Says which duties each objective's cards have, by the objective's number; whether any changed.</summary>
    public bool SetDuties(IReadOnlyDictionary<string, IReadOnlyList<string>> byObjective) => new ObjectiveMembers(this).SetDuties(byObjective);

    internal void Change(string objective, Func<Objective, Objective> change) => ChangeSections(section => section is Phase phase
        ? phase with { Objectives = [.. phase.Objectives.Select(each => each.Number == objective ? change(each) : each)] }
        : section);

    private void ChangePhase(int number, Func<Phase, Phase> change) =>
        ChangeSections(section => section is Phase phase && phase.Number == number ? change(phase) : section);

    internal void Replace(PlanSection before, PlanSection after) => ChangeSections(section => ReferenceEquals(section, before) ? after : section);

    private void ChangeSections(Func<PlanSection, PlanSection> change) => State = State with { Sections = [.. State.Sections.Select(change)] };

    internal string NewId(string kind)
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

    internal Objective? ObjectiveNumbered(string number) => Objectives.FirstOrDefault(objective => objective.Number == number);

    internal Objective Required(string number) =>
        ObjectiveNumbered(number) ?? throw new ProjectEditRefusedException($"there is no objective {number}");

    internal ProjectRefusal? CriterionAsShown(string objective, int index, string shown)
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

    internal string Place(string objective, int index) => string.Create(CultureInfo.InvariantCulture, $"{objective} #{index + 1}");

    private static DateOnly? Date(string text) =>
        DateOnly.TryParseExact(text.Trim().Trim('`'), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date) ? date : null;

    internal string Cell(string? text, string what) => OneLine(text, what).Replace('|', '/');

    internal string OneLine(string? text, string what)
    {
        string clean = (text ?? string.Empty).Trim();

        return clean.Length > 0 && clean.IndexOfAny(['\n', '\r']) < 0 ? clean : throw new ProjectEditRefusedException($"{what} must be one line of text");
    }
}
