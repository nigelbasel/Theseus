[How Theseus works](../how-theseus-works.md) · [Design pages](index.md)

# Projects

A project is a plan and a home folder. Theseus keeps the plan in its own data folder: phases, objectives, their criteria
and the workstreams that serve each one. It adds what the board knows, and shows the result as the project view.
Sessions change the plan through Theseus's project tools; the user changes it from the view. Theseus writes the plan out
as `project.md` in the home folder, for people and sessions to read, and never reads it back.

The goal is that the plan drives real work: each workstream of the plan is a piece of work done by
one card, which moves through the stages of its pipeline; the user keeps the gates that matter (accepting a spec,
accepting the finished report); Theseus keeps the rest (checks on each coding step, accepting reports between steps,
telling and starting the right card). Everything the user must decide gathers in one place, the project's Waits for
you.

## Where it sits in the layers

```mermaid
flowchart TD
    subgraph App["Theseus.App"]
        Views["ProjectView, ProjectTabStrip, KanbanView"]
        VMs["App/ViewModels<br/>ShellViewModel.Projects, ProjectViewModel,<br/>ReportDesk, OverviewDesk, SpecWindowViewModel"]
        Comp["ProjectsModule, ServerModule, LinksModule"]
        Svc["StepChecks, BoardCheckCards"]
    end
    subgraph Model["Theseus.Model/Projects"]
        File["File: ProjectFile, reader, IProjectReadings"]
        Plan["Plan: Project, ProjectStates, ports"]
        Agg["BoardProject, ProjectSet"]
        Changes["Changes: ProjectDecision, ProjectRefusal,<br/>CriterionTick, ObjectiveAddition, ..."]
        Pieces["Pieces: PieceOfWork, StageNode, PieceTree"]
        Gates["Gates: SpecGates, ReportGate, stores"]
        Life["Lifecycle: overview, waits, start requests"]
        Uses["UseCases: AcceptReport,<br/>ProjectRun, StepCheckStart, StepCheckEnd,<br/>MoveObjective, MergeObjectives, ..."]
        Checks["Checks: CheckHistory, StepCheckRecords"]
    end
    Mcp["Model/Mcp: ProjectTools, PlanShapeTools, CheckTools"]
    Kanban["Model/Kanban"]
    Infra["Theseus.Infrastructure<br/>StoredProjects, ProjectDocumentRepository,<br/>ProjectMarkdown, ProjectFolderWatcher,<br/>OverviewRecordFiles, Edge"]
    Views --> VMs
    VMs --> Agg
    VMs --> Uses
    Svc --> Uses
    Mcp --> Agg
    Mcp --> File
    Mcp --> Checks
    Agg --> Changes
    Agg --> Pieces
    Agg --> Gates
    Agg --> Life
    Pieces --> File
    Uses --> File
    Kanban --> Pieces
    Infra -.->|implements ports of| File
    Comp --> Infra
```

The model owns the plan: reading and editing the text, working out each piece's stages and gates, and the use cases
that change several things at once. Infrastructure reads and writes the files behind two ports. The App's view models
build the view from the model and run the sequences that need the board (telling a card, starting one, asking the
user). Sessions reach the same model through the MCP tools in `Model/Mcp`, whose writes run on the UI thread.

## Scenarios

| Scenario | What it shows |
|---|---|
| [A change on disk reaches the board](#a-change-on-disk-reaches-the-board) | the folder watcher, background reads, the view rebuilt |
| [The user edits the plan from the view](#the-user-edits-the-plan-from-the-view) | one write path, refused when the plan changed |
| [A session ticks a criterion](#a-session-ticks-a-criterion) | a project tool's write, run on the tool's thread |
| [A session says which stage it is at](#a-session-says-which-stage-it-is-at) | `now_at`, a skip, and a refused skip |
| [A project file does not read](#a-project-file-does-not-read) | the dimmed card, and an updater card to fix it |
| [A stored plan does not read](#a-stored-plan-does-not-read) | the ways back |
| [The projects move into the store](#the-projects-move-into-the-store) | the one-time import, checked |
| [Creating a project](#creating-a-project) | the folder, the file, and a lead card started |
| [Starting and stopping a project](#starting-and-stopping-a-project) | the start plan, and the cards it skips |
| [Closing a project and reopening it](#closing-a-project-and-reopening-it) | cards stopped, duties paused, archived cards restored |
| [Accepting a spec on the board](#accepting-a-spec-on-the-board) | the owner's gate passed, the card told or started |
| [A session reports the spec accepted in its tab](#a-session-reports-the-spec-accepted-in-its-tab) | reported, then confirmed on the board |
| [Sending a spec back](#sending-a-spec-back) | the card told why |
| [Checking a coding step](#checking-a-coding-step) | review and tests cards, passes, and giving up |
| [A report between steps is accepted by Theseus](#a-report-between-steps-is-accepted-by-theseus) | after checks converge and diagrams draw |
| [Accepting a report](#accepting-a-report) | delivered criteria ticked, the objective marked Done |
| [Sending a report back](#sending-a-report-back) | the link reopened and the card told |
| [A session asks to start a paused card](#a-session-asks-to-start-a-paused-card) | the user allows, refuses, or the request lapses |
| [A criterion nobody works on is told to the lead](#a-criterion-nobody-works-on-is-told-to-the-lead) | found at two looks, told once |
| [A card is named by two projects](#a-card-is-named-by-two-projects) | the clash and keeping it in one |
| [Showing the measures](#showing-the-measures) | figures worked out in the background |
| [Making the overview report](#making-the-overview-report) | Markdown, then a PDF printed offline |

## Code folders

| Folder | What is there |
|---|---|
| `src/Theseus.Model/Projects` | `Project`, the plan and its rules; `BoardProject` and `ProjectSet`, each project joined to the board |
| `src/Theseus.Model/Projects/File` | a project as the board reads it, its reader, how it is read and changed, the folder-watch port, background reads |
| `src/Theseus.Model/Projects/Pieces` | pieces of work, stage nodes, pipelines, the piece tree, rollups, the piece event log |
| `src/Theseus.Model/Projects/Gates` | spec gates, acceptances and their stores, report gates, things sent back, telling sessions |
| `src/Theseus.Model/Projects/Checks` | review and tests passes on a coding step, verifier cards, and the measures drawn from them |
| `src/Theseus.Model/Projects/Lifecycle` | the project overview and its waits, start requests, start, stop and close |
| `src/Theseus.Model/Projects/Changes` | the changes a project makes to itself, what it decided about each, and its typed refusals in words |
| `src/Theseus.Model/Projects/UseCases` | accepting a report, ticking delivered criteria, starting and stopping a project, step checks |
| `src/Theseus.Model/Projects/OverviewReports` | the overview report, in Markdown and PDF |
| `src/Theseus.Model/Projects/Plan` | the plan as Theseus keeps it: phases, objectives, criteria, cards, rounds, decisions and history |
| `src/Theseus.Model/Projects/Holdouts` | which cards may write to a holdout folder |
| `src/Theseus.Model/Duties/UseCases/ProjectClosing.cs` | closing and reopening a project, which pauses and resumes its duties |
| `src/Theseus.Model/Kanban` | the columns and filter of the All projects view |
| `src/Theseus.Model/Mcp/ProjectTools.cs`, `CheckTools.cs` | the MCP tools sessions use to write the file's structured lines and record checks |
| `src/Theseus.Infrastructure/Persistence/Projects` | the stored plans, the import, the written-out file, the folder watcher, a workstream's records folder, the overview's file access |
| `src/Theseus.Infrastructure/Formats/Projects` | the plan as Markdown, the one-time import, and its check |
| `src/Theseus.Infrastructure/Platform/Edge` | drawing diagrams and printing PDF with headless Edge |
| `src/Theseus.App/ViewModels` | `ShellViewModel.Projects.cs`, `Project*`, `Phase*`, `Objective*`, `Round*`, `Piece*`, `Stage*`, `Kanban*`, `ReportDesk`, `OverviewDesk`, `Spec*` and `Report*` view models |
| `src/Theseus.App/Services` | `StepChecks`, which runs the checks of a coding step off the UI thread |
| `src/Theseus.App/Views` | `ProjectView`, `ProjectTabStrip`, `KanbanView` |
| `src/Theseus.App/Composition` | `ProjectsModule`; the overview report is wired in `LinksModule`, the project tools in `ServerModule`, diagram drawing in `FrameModule` |

The view models sit in the App project's flat `App/ViewModels` folder, not in `Theseus.ViewModels`. The small stores for
spec acceptances, reported acceptances and sent-back work live in `Model/Projects/Gates` and use the guarded file in
`Model/Persistence`; the shell creates them in `App/ViewModels/ShellStores.cs`.

## The object model

### The project file

```mermaid
classDiagram
    class ProjectFileReading {
        +string Name
        +ProjectReadingStatus Status
        +ProjectFile File
        +string Folder
        +string Text
        +Artefacts
        +bool IsReadable
    }
    class ProjectReadingStatus {
        <<enumeration>>
        Readable
        Pinned
        Unreadable
    }
    class ProjectFile {
        +string Name
        +string Title
        +string Kit
        +string PrimaryBranch
        +Rounds
        +Objectives
        +Workstreams
        +CurrentPhase
    }
    class ProjectPhase {
        +int Number
        +string Name
        +string ExitGate
        +PlanState State
    }
    class ProjectObjective {
        +string Number
        +string Title
        +int Round
        +Pipelines
        +PlanState State
        +bool IsDone
    }
    class ProjectCriterion {
        +string Text
        +bool IsTicked
        +string Evidence
        +CriterionWaiting Waiting
    }
    class ProjectWorkstreamRow {
        +string Workstream
        +string Slug
        +string Branch
        +string Repos
        +string What
    }
    class ProjectRound {
        +int Number
        +string Name
        +DateOnly Began
        +string Why
    }
    class PipelineKind {
        <<enumeration>>
        Feature
        Bug
        Freeform
    }
    ProjectFileReading --> ProjectReadingStatus
    ProjectFileReading --> "0..1" ProjectFile
    ProjectFile *-- "many" ProjectPhase
    ProjectFile *-- "many" ProjectRound : rounds table
    ProjectPhase *-- "many" ProjectObjective
    ProjectObjective *-- "many" ProjectCriterion
    ProjectObjective *-- "many" ProjectWorkstreamRow
    ProjectObjective --> "many" PipelineKind
```

A reading is a project as the board sees it: readable with a `ProjectFile`, pinned to an older method kit and not
read further, or unreadable with a reason. Its text is the stored plan written as Markdown in memory, read by the same
reader the import uses, so what the board shows and what `project.md` says are one thing. A file has phases, and each phase has objectives. An objective has criteria
to tick, the pipelines it uses, and a table of the workstreams that serve it. An objective is done when it has criteria
and every one is ticked. A criterion can carry its
evidence and a note of what it waits on. A phase's exit gate is plain text, shown and not checked. Rounds come from the
file's rounds table; a file with none has one implicit first round. A reading also carries each workstream's
artefacts, the record files found in its records folder.

### The plan and its store

```mermaid
classDiagram
    class Project {
        +ProjectState State
        +Begin(by, at)
        +MadeBy(card)
        +TickCriterion(...) ProjectDecision
        +AddObjective(...) ProjectDecision
        +SetCriteria(...) ProjectDecision
        +RecordRound(...) ProjectDecision
        +SetWaiting(...) ProjectDecision
        +RecordDecision(...)
        +AddMember(...)
    }
    class ProjectState {
        +ProjectId Id
        +string Name
        +string Title
        +Sections
        +History
    }
    class PlanSection {
        <<abstract>>
    }
    class Phase
    class Objective
    class Criterion
    class Member
    class HistoryEntry {
        +At
        +By
        +ProjectChangeKind Kind
        +string Subject
    }
    class ProjectStates {
        +Of(objective, phase) PlanState
        +Of(phase) PlanState
    }
    class IProjectRepository {
        <<interface>>
        +Problem
        +List() ListedProjects
        +Load(id) Project
        +Save(project) bool
        +RestoreBackup(id) bool
        +SetAside(id) bool
    }
    class ObjectiveMembers {
        cards and their duties
    }
    class CriterionAsks {
        what criteria wait on
    }
    class PlanRecords {
        rounds and decisions
    }
    class ProjectDocumentRepository {
        projects.json, projects/id.json
    }
    Project --> ProjectState
    Project ..> ObjectiveMembers : passes calls to
    Project ..> CriterionAsks : passes calls to
    Project ..> PlanRecords : passes calls to
    ProjectState *-- "many" PlanSection
    ProjectState *-- "many" HistoryEntry
    PlanSection <|-- Phase
    Phase *-- "many" Objective
    Objective *-- "many" Criterion
    Objective *-- "many" Member
    ProjectStates ..> Objective : works out its state
    IProjectRepository <|.. ProjectDocumentRepository
    IProjectRepository --> Project
```

`Project` is the plan and its rules; its state is never changed in place. Each project has its own document, and
`projects.json` lists every project's id and home folder. Whether an objective is Done, Under way or Next is never kept:
`ProjectStates` works it out from its criteria and the cards at work. Only Later is kept. `Project` is the one way in;
it passes the changes to its cards, to what its criteria wait on, and to its rounds and decisions on to the class that
keeps each. Each kind of section renumbers its own objectives when the plan is reshaped.

### Reading and changing a project

```mermaid
classDiagram
    class IProjectReadings {
        <<interface>>
        +ActiveCards
        +ReadAll(projectsFolder) readings
        +Read(projectsFolder, name) ProjectFileReading
        +Change(reading, change) ProjectFileReading
        +RestoreBackup(reading)
        +ImportAgain(reading)
    }
    class StoredProjects
    class ProjectIntake {
        +Take(home) ListedProject
        +TakeAgain(listed)
    }
    class IProjectImport {
        <<interface>>
    }
    class IProjectExport {
        <<interface>>
        +Write(id, home, text) ProjectExportOutcome
    }
    class ProjectFileImport
    class ProjectFileExport
    class ImportCheck {
        +Problem
    }
    class ProjectMarkdown {
        +Render(state) string
    }
    class ProjectMarkdownImport {
        +As(id) Project
    }
    class IProjectFolderEvents {
        <<interface>>
        +event Changed
        +Watch(folder) ProjectFolderWatch
    }
    class ProjectFolderWatcher {
        quiet 500 ms, longest 1.5 s
    }
    class BackgroundProjectReads {
        +Current readings
        +Members
        +MarkStale(change)
        +CardsAtWork(cards)
        +Request(folder)
        +event Changed
    }
    class ProjectEditRefusedException
    IProjectReadings <|.. StoredProjects
    StoredProjects --> IProjectRepository
    StoredProjects --> ProjectIntake
    StoredProjects --> IProjectExport
    StoredProjects ..> ProjectMarkdown
    StoredProjects ..> ProjectEditRefusedException : refused, or not saved
    ProjectIntake --> IProjectImport
    ProjectIntake --> IProjectRepository
    IProjectImport <|.. ProjectFileImport
    IProjectExport <|.. ProjectFileExport
    ProjectFileImport ..> ProjectMarkdownImport
    ProjectFileImport ..> ImportCheck
    IProjectFolderEvents <|.. ProjectFolderWatcher
    BackgroundProjectReads --> IProjectReadings
    BackgroundProjectReads --> IProjectFolderEvents
```

Every change is an action on `Project`, made and saved whole or refused with `ProjectEditRefusedException`; a change that
cannot be saved is undone. The written `project.md` ends with a line that says Theseus wrote it and carries a fingerprint
of its text. A file that no longer matches its fingerprint was changed outside Theseus: a copy is kept in the data folder
(the last ten), the file is written again, and the project's history says so. A home folder whose `project.md` names no
stored project is imported when it is read.

`BackgroundProjectReads` keeps the current readings and which cards each project names, reads off the UI thread, and
remembers members while a project cannot be read so its cards do not fall out of it. When a card starts or stops work,
its project is read again, since the states of its objectives may change. The piece ids and the remembered members are
saved on the read's worker thread, so a read lands on the UI thread without touching the disk.

### A project on the board

```mermaid
classDiagram
    class ProjectSet {
        +All
        +Places
        +Clashes
        +Named(name) Project
    }
    class BoardProject {
        +ProjectFileReading Reading
        +ProjectFile File
        +Pieces
        +Members
        +OpenPieces
        +WorkedPieces
        +Clashes
        +Overview(facts) ProjectOverview
        +GateOf(slug) OwnerGate
        +Owns(cardKey) bool
    }
    class ProjectBoardFacts {
        +Acceptances
        +Reported
        +Cards
        +Links
        +StageReports Reports
        +AsksForLessons(project, piece) bool
    }
    class CardPlaces {
        +ProjectMembers Members
        +ProjectOf(card) string
        +Placed(key, workstream)
    }
    class ProjectClash {
        +string CardKey
        +Projects
    }
    class ProjectOverview {
        +string Sentence
        +Phases
        +Waits
        +Held
        +Underway
    }
    class WaitItem {
        +WaitKind Kind
        +string Text
        +string CardKey
    }
    class OwnerGate {
        +GateState Status
        +string Version
        +bool IsPassed
    }
    class PieceOfWork
    ProjectSet *-- "many" BoardProject
    ProjectSet *-- CardPlaces
    BoardProject --> ProjectBoardFacts : reads once
    BoardProject --> CardPlaces
    BoardProject *-- "many" PieceOfWork
    BoardProject --> "many" ProjectClash
    BoardProject ..> ProjectOverview : builds
    BoardProject ..> OwnerGate : works out
    ProjectOverview *-- "many" WaitItem
```

`BoardProject` joins one readable file with what the board knows: cards, links, spec acceptances, reported acceptances and
what sessions said about their stages. It builds its pieces of work once, on construction, so every question about the
project is answered from one consistent picture. `ProjectSet` builds every readable project and `CardPlaces`, which
knows which project each card belongs to. `Overview` gathers everything that waits for the user into `WaitItem`s, each
of one `WaitKind`: accept a spec, confirm an acceptance, answer, unblock, confirm a report, a proposal, a start request,
clear verifiers, reset a breaker, raise a budget, checks stuck, keep a card in one project, and others.

### A project's changes

```mermaid
classDiagram
    class Project {
        +TickCriterion(objective, index, shown, ticked, evidence)
        +AddObjective(phase, title, criteria, waiting, after, pipeline, state)
        +SetCriteria(objective, criteria, waiting)
        +RecordRound(round)
        +SetWaiting(objective, index, shown, WaitingRequest)
    }
    class ProjectDecision~TChange~ {
        +TChange Change
        +ProjectRefusal Refusal
        +OrRefuse() TChange
    }
    class ProjectRefusal {
        +ProjectRefusalKind Kind
        +string Objective
        +int Phase
        +int Criterion
        +string Text
        +string Answer
    }
    class ProjectRefusalKind {
        <<enumeration>>
        NoSuchPhase
        NoSuchObjective
        NotInPhase
        ChangedSince
        NeedsEvidence
        CriterionTwice
        Ticked
        NotAQuestion
        AlreadyAnswered
        ...
    }
    class ProjectRefusalWords {
        +Text string
    }
    class ProjectEditRefusedException {
        +ProjectRefusal Refusal
    }
    Project ..> ProjectDecision~TChange~ : decides
    ProjectDecision~TChange~ --> "0..1" ProjectRefusal
    ProjectRefusal --> ProjectRefusalKind
    ProjectRefusalWords ..> ProjectRefusal : words
    ProjectEditRefusedException --> "0..1" ProjectRefusal
```

Ticking a criterion, adding an objective, recording a round, setting criteria and setting what a criterion waits on are
methods on `Project`. Each checks its rule and returns a `ProjectDecision`: the change made (`CriterionTick`,
`ObjectiveAddition`, `RoundRecord`, `CriteriaAddition`, `WaitingChange`), or a `ProjectRefusal`: a `ProjectRefusalKind` with the
facts it concerns, never a sentence. Nothing is half made. `IProjectReadings` loads the project, lets the caller change
it, and saves it. `OrRefuse` carries a refusal out of the change in `ProjectEditRefusedException`, and
`ProjectRefusalWords` words it once, so a session's tool and the user's button say the same thing.

```mermaid
flowchart LR
    T["ProjectTools<br/>sessions"] --> P["Project<br/>rule + change"]
    B["ProjectViewFileEdits<br/>app buttons"] --> P
    U["TickDeliveredCriteria<br/>accepting a report"] --> P
    P -->|ProjectRefusal| T
    P -->|ProjectRefusal| B
    P --> R["IProjectReadings<br/>load, change, save"]
    R --> S[("the project's document")]
    R --> F["project.md, written out"]
```

### Reshaping the plan

```mermaid
classDiagram
    class IPlanReshaping {
        <<interface>>
        +Decide(Project) ProjectDecision~PlanReshape~
    }
    class Project {
        +Reshape(IPlanReshaping, date) ProjectDecision~PlanReshape~
    }
    class PlanReshape {
        +Sections
        +ProjectChangeKind Kind
        +string Subject
        +string Decision
    }
    class ReshapedPlan {
        +Take(objective)
        +Put(objective, phase, index)
        +Replace(objective)
        +Merged(gone, into)
        +Sections
        +Renumbered
    }
    class ShownPlan {
        +TryObjective(number, shownTitle) bool
        +TryCriterion(objective, index, shown) bool
        +Named(objective)
    }
    IPlanReshaping <|.. MoveObjective
    IPlanReshaping <|.. MoveCriterion
    IPlanReshaping <|.. MergeCriterion
    IPlanReshaping <|.. RemoveCriterion
    IPlanReshaping <|.. MergeObjectives
    IPlanReshaping <|.. RemoveObjective
    Project ..> IPlanReshaping : asks it to decide
    MoveObjective ..> ShownPlan : finds as shown
    MoveObjective ..> ReshapedPlan : renumbers
    ReshapedPlan ..> ObjectiveMoves : moves references
    IPlanReshaping ..> PlanReshape : returns
```

Moving an objective, and moving, merging or removing a criterion or an empty objective, are use cases in
`Projects/UseCases`, one record each. Each finds what it changes as the caller saw it (`ShownPlan`), refuses with a
`ProjectRefusal` when it is not there or reads otherwise, and builds the plan as it would be with `ReshapedPlan`: an
objective taken out closes its gap, one put in opens a place, gaps the plan already had are kept, and `ObjectiveMoves`
carries every renumbered number in Waiting, Evidence and Round lines and the Rounds table with its objective. A merged
objective's number maps to the one it went into. Decisions rows are history and are never renumbered.

`Project.Reshape` is the one way in: it applies the plan the use case built, records the change in the history, and adds
a dated decision row naming the places by title. The six tools (`PlanShapeTools`, read by `ProjectTools`) and the
objective's menu in the project view (`PlanShapeMenu`) both make these records, so a change and its decision row are
the same whoever makes it. Both also write the decision to `piece-events.jsonl` once the change is written. A session's
is told under its card in the standup. The owner's (`PieceEvents.OwnerDecided`) is on no card, so `StandupBuilder` tells
it in the summary, naming its project. Any other edit in the project view that records a decision, such as an answer to a
criterion's ask, goes the same way.

```mermaid
flowchart LR
    S[Session] -->|move_objective etc.| T["ProjectTools,<br/>PlanShapeTools"]
    B["Board: objective menu,<br/>PlanShapeMenu"] --> U
    T --> U["Use case:<br/>MoveObjective, ..."]
    U --> P["Project.Reshape"]
    P --> R["IProjectReadings:<br/>the store, then project.md"]
    P --> D["Decision row naming<br/>both places by title"]
    P -->|once written| E["PieceEvents:<br/>a Decision event"]
    E --> St["StandupBuilder"]
```

```mermaid
sequenceDiagram
    participant Lead as Lead session
    participant Tool as move_objective
    participant Plan as Project
    participant Case as MoveObjective
    Lead->>Tool: move "Plain words" after 4.26
    Tool->>Plan: Reshape(MoveObjective, today)
    Plan->>Case: Decide(project)
    Case-->>Plan: sections renumbered, decision text
    Plan->>Plan: apply, history, decision row
    Plan-->>Tool: PlanReshape
    Tool-->>Lead: moved, with its decision row
```

### Pieces of work and stage nodes

```mermaid
classDiagram
    class PieceOfWork {
        +string Name
        +string CardKey
        +string ObjectiveNumber
        +PipelineKind Pipeline
        +PieceKind Kind
        +int Round
        +bool IsCurrentPiece
        +PieceStatus Status
        +PieceLessons Lessons
        +bool OwesLessons
    }
    class PieceLessons {
        +string File
        +string SkippedBecause
    }
    class PieceCard {
        +string Key
        +SessionLifecycle Lifecycle
        +WorkstreamRole Role
        +bool IsBlocked
    }
    class StageNode {
        <<abstract>>
        +PipelineStage Stage
        +StageNodeState State
        +string Reason
        +string RecordFile
    }
    class WorkStageNode
    class FreeformStageNode
    class SpecStageNode {
        +bool AwaitsAcceptance
        +bool IsChangedSinceAccepted
    }
    class VerifyStageNode {
        +Verifiers
    }
    class RecordStageNode
    class PieceStatus {
        +StageNodeState State
        +string Text
        +For(piece) PieceStatus
    }
    class PieceTree {
        +Roots
        +Rounds
        +ThenWorkedOn
    }
    class PieceNode {
        +PieceOfWork Piece
        +Children
    }
    StageNode <|-- WorkStageNode
    WorkStageNode <|-- FreeformStageNode
    StageNode <|-- SpecStageNode
    StageNode <|-- VerifyStageNode
    StageNode <|-- RecordStageNode
    PieceOfWork *-- "many" StageNode : in pipeline order
    PieceOfWork --> "0..1" PieceCard
    PieceOfWork --> "0..1" PieceLessons
    PieceOfWork ..> PieceStatus
    PieceTree *-- "many" PieceNode
    PieceNode --> PieceOfWork
```

A piece of work is one workstream row of the file: one card working one objective. Its stages are stage nodes, one per
stage of its pipeline, and the kind of node says what decides its state: the spec stage waits on the user's acceptance,
the verify stage on review and tests, the implement stage is the work itself, and the rest are stages with a record
file. `PieceStatus` sums a piece up in one state and says who acts next. `PieceTree` arranges pieces as the view shows
them: a piece handed on to another card sits beneath it, and pieces are grouped by round.

### Pipelines and stage reports

```mermaid
classDiagram
    class StageCalculator {
        +StagesOf(pipeline) stages
        +RecordFileOf(pipeline, stage) string
        +PipelineFor(pipelines, files) PipelineKind
        +Calculate(pipelines, artefacts, acceptance) WorkstreamStage
    }
    class PipelineStage {
        <<enumeration>>
        Research
        Spec
        Plan
        Implement
        Verify
        Review
        Compound
    }
    class StageReportBook {
        +Report(cardKey, SessionStageReport)
        +Skip(project, piece, stage, reason, at)
        +Forget(cardKey)
        +NowAtOf(cardKey) SessionStageReport
        +SkipsOf(project, piece)
        +event Changed
    }
    class SessionStageReport {
        PipelineStage Stage
        string Doing
        At
    }
    class PieceEvents {
        +Stage(...)
        +Criterion(...)
        +SpecAccepted(project, slug)
        +ReportConfirmed(link, from)
    }
    class JsonLinesLog~PieceEvent~
    StageCalculator --> PipelineStage
    StageReportBook o-- SessionStageReport
    PieceEvents --> JsonLinesLog~PieceEvent~ : piece-events.jsonl
```

`StageCalculator` knows each pipeline's stages and the record file each stage writes in the piece's records folder,
`work/<slug>`: a feature passes through seven stages; a bug skips the plan, and its spec is a rule in `fix.md`; a
freeform piece has one stage, Work. A stage counts as reached when its record file is there. What a session says with
`now_at` is held in memory by `StageReportBook` until the card next launches; a skip is kept on disk, with its reason.
`PieceEvents` appends what happened to each piece to a line log, which the overview and the time reports read.

### Gates and their stores

```mermaid
classDiagram
    class SpecGates {
        +SpecOf(reading, slug) SpecAtGate
        +State(spec, accepted, reported) OwnerGate
        +WhoMayReport(...) string
        +Report(spec, version, card, title, words, now)
    }
    class SpecAtGate {
        Project
        Slug
        ContentHash
        bool IsRule
        Text
    }
    class SpecAcceptanceStore {
        +Latest(project, slug) SpecAcceptance
        +WhyNotAccept(spec) string
        +AcceptIfConfirmed(spec, confirm, now, question, by, how) bool
    }
    class ReportedAcceptanceStore {
        +For(project, slug) ReportedAcceptance
        +Report(report)
        +Remove(project, slug)
    }
    class ReportGate {
        +Of(link, objective, links, isCodingStep, checksConverged) ReportGateKind
        +IsFinished(link, objective, links) bool
    }
    class ReportGateKind {
        <<enumeration>>
        Owner
        Theseus
        AfterChecks
    }
    class SentBackBook {
        +Of(cardKey) SentBack
        +Add(sent)
        +Answered(cardKey) bool
        +History() everything sent back
    }
    class SessionTells {
        +Tell(...) bool
        +Queue(...) bool
    }
    SpecGates ..> SpecAtGate
    SpecGates ..> SpecAcceptanceStore
    SpecGates ..> ReportedAcceptanceStore
    ReportGate --> ReportGateKind
```

There are two gates. The spec gate is the user's: an acceptance records the project, the piece, a hash of the spec
text and who accepted it and how, and the gate has passed only while the spec on disk still has that hash. The report
gate decides who accepts a report: Theseus for a report between two steps of one objective (for a coding step, only
after its checks converge), and the user for the objective's finished report. Work sent back is kept in `SentBackBook`
until the card answers, and every send-back stays in its history, `sent-back.history.jsonl`, for the Measures tab, both saved in the background; the card is told through `SessionTells`, on its next turn or in its next opening.

### Running a project

```mermaid
classDiagram
    class ProjectRun {
        +Start(project)
        +StartSelected(cards, projects)
        +Stop(project)
        +StopSelected(cards, projects) keys
        +Remember(projects)
    }
    class ProjectOnBoard {
        Name
        Title
        bool IsStopped
        ProjectStart StartPlan
        ProjectStop StopPlan
        MemberKeys
    }
    class ProjectStart {
        +bool MakesLead
        +Keys
        +Skipped
        +bool CanStart
        +For(title, pieces, runState) ProjectStart
    }
    class ProjectStop {
        +Keys
        +bool CanStop
        +For(title, pieces) ProjectStop
    }
    class ProjectClosing {
        +Plan(project, kind) ProjectClose
        +Close(project, kind) bool
        +Reopen(name, title) bool
    }
    class ProjectClosures {
        +Holds(settings, workstream) bool
        +Close(settings, project, closure)
        +Reopen(settings, project)
    }
    class StartRequestBook {
        +Pending
        +Ask(card, requester, instruction, reason)
        +Decide(id, status, note)
        +event Changed
    }
    class StartRequestStatus {
        <<enumeration>>
        Pending
        Allowed
        Refused
        Lapsed
    }
    ProjectRun ..> ProjectOnBoard
    ProjectOnBoard --> ProjectStart
    ProjectOnBoard --> ProjectStop
    ProjectClosing ..> ProjectClosures
    ProjectClosing ..> ProjectRun : stops through it
    StartRequestBook --> StartRequestStatus
    class UnattendedWork {
        +Look()
    }
    class UnattendedCriteria {
        +All
    }
    UnattendedWork ..> UnattendedCriteria
```

`ProjectRun` turns Start and Stop on a project into the set of cards to start or stop. `ProjectStart` decides from the
pieces which cards start, which are skipped and why, and whether the project needs a lead card first; on a project
stopped earlier, it starts the cards that were running when it stopped. `ProjectClosing` lives in the Duties feature,
because closing a project also pauses its duties: it stops the project, records the closure in settings, and archives
its cards when asked to. A closed project starts nothing, whoever asks, until it is reopened. `StartRequestBook` holds
a session's request to start a card the user paused.

### Checks on a coding step

```mermaid
classDiagram
    class StepChecks {
        +Asked(builder, onlyIfNeverChecked) Task
        +PassFinished(builder) Task
        +CloseIfFinished(builder) Task
        +IsFinished(builder) bool
        +RemoveEndedScratch(worktrees) Task
    }
    class StepCheckStart {
        +Run(step, onlyIfNeverChecked) string
    }
    class StepCheckEnd {
        +Run(step, finished) CheckHistory
        +CloseIfIdle(step, finished, isRunning) bool
    }
    class ICheckCards {
        <<interface>>
        CardFor(step, role, reach, brief) string
        IsRunning(key) bool
        Start(key, brief) string?
        Tell(builder, text, start)
        TellLead(builder, text)
        Pause(builder, reason)
        LiftPause(builder)
    }
    class BoardCheckCards
    class StepCheckRecords {
        +Read() CheckHistory
        +Begin() CheckHistory
        +Stall(why)
        +Clear()
        +Told()
        +Close(why)
        +Review(half) CheckPass
        +Tests(half) CheckPass
    }
    class CheckHistory {
        PassLimit 5
        +bool IsConverged
        +bool HasGivenUp
        +Open findings
    }
    class FinishedSteps {
        +Of(step) FinishedStep?
    }
    class FinishedStep {
        +string Why
        +bool HasLanded
        +bool GoesOn
        +DateTimeOffset? ReportedUtc
    }
    class StuckChecks {
        +RunAgain(builder)
        +Accept(builder, reason)
        +SendBack(builder, note)
        +Stop(builder)
    }
    class CommitsSinceCheck {
        +Of(builder, commit) int?
    }
    class StepTestChanges {
        +Of(step) TestComparison
    }
    class TestChanges {
        +Compare() TestComparison
    }
    class ITestLanguage {
        <<interface>>
        +Read(source) WrittenTests
    }
    class CSharpTests
    class ScriptTests
    class MovedTests {
        +Has(test) bool
    }
    class TestsOfOneName {
        +AreNewlySkipped bool
    }
    class SharedCode {
        +Helpers
        +ReachedBy(words, setUps) SharedReach
    }
    class StopsAcrossFiles {
        +ReachedBy(names)
    }
    class ComparedTests {
        +Weakened findings
        +Landed
        +Into(review, before) ReviewHalf
    }
    class ComparedTestsForReview {
        +string Text
    }
    class EarlierComparisons {
        +OpenFrom
        +From
        +To
    }
    class SpecForReview {
        +string Version
        +string? Text
    }
    class CheckTools {
        record_review
        record_tests
        +Call(name, session, arguments)
    }
    class TestsClaim {
        +Disagreement string?
        +Kept TestsHalf
    }
    class RecordedRuns {
        +On(commit) RecordedSuite
        +ScenariosOn(commit, primary) list
    }
    class RecordedSuite {
        +Tests RecordedTests?
        +BrokenOff TestRun?
        +AlwaysPassed(test) bool?
    }
    CheckTools ..> TestsClaim
    TestsClaim --> RecordedRuns
    RecordedRuns ..> RecordedSuite
    RecordedRuns ..> RecordedScenario
    StepChecks ..> StepCheckStart
    StepChecks ..> StepCheckEnd
    StepChecks ..> FinishedSteps
    FinishedSteps ..> FinishedStep
    StepCheckEnd ..> FinishedStep
    StepCheckStart --> ICheckCards
    StepCheckEnd --> ICheckCards
    ICheckCards <|.. BoardCheckCards
    StepCheckStart --> StepCheckRecords
    StepCheckEnd --> StepCheckRecords
    StepChecks --> RefreshBatch
    StepChecks ..> ChecksHold
    StalledChecks ..> ChecksHold
    StuckChecks --> StepCheckRecords
    StepChecks ..> CommitsSinceCheck
    StepChecks ..> StepTestChanges
    StepTestChanges ..> TestChanges
    TestChanges ..> MovedTests
    TestChanges ..> TestsOfOneName
    TestChanges ..> StopsAcrossFiles
    CSharpTests ..> SharedCode
    ScriptTests ..> SharedCode
    TestChanges --> ITestLanguage
    ITestLanguage <|.. CSharpTests
    ITestLanguage <|.. ScriptTests
    StepCheckRecords --> ComparedTests
    ComparedTestsForReview --> ComparedTests
    CheckHistory --> EarlierComparisons
    StepChecks ..> SpecForReview
    StepCheckRecords ..> CheckHistory
    CheckTools --> StepCheckRecords
```

A coding step is checked by two other cards: a reviewer, which reads the step's worktree and builds nothing, and a tester,
which builds in a scratch worktree, a copy at the step's commit (`CheckStepFacts.Scratch`), so its builds never lock the
builder's files. The copy is made afresh whenever the tests start, a resumed pass too. Nothing puts a tester near the
step's worktrees: its folders leave out all its builder's, a start adds none of the row's, and `StartFolders` does not
move it to the workstream folder that holds them. A pass has two halves, recorded by the two cards through `record_review` and `record_tests`; when both are in, the pass is complete.
`StepCheckEnd` then tells the builder to finish if the pass is clean, to fix the findings and go round again if not, or,
after five passes that never converge, pauses the builder and hands the step to the project's lead, recording that in
`checks-pass.json`. The lead decides with `settle_checks`, which `LeadSettlesChecks` carries out: another pass, the card sent
back with a note, or the owner asked, in the lead's words. Waits for you shows the step only once the lead has asked, or when
the project has no lead running to hand it to. The lead's run_again and send_back are refused while what holds the owner's
same choices holds the card, and a send_back whose note reaches no session, since `ICheckCards.Tell` says it was neither
given nor started, puts the pause back, leaving only the note for its next start. Once the owner is asked, the lead may still
run_again or send_back when it gives his answer from its own tab as `owners_answer`: `StepCheckRecords.OwnerAnswered` takes his
question out of Waits for you, and the step is the lead's again, even when the note then reaches no session. The use cases reach the board only through `ICheckCards`, implemented over the shell
by `BoardCheckCards`.

```mermaid
sequenceDiagram
    participant Lead as Project's lead
    participant Tool as SettleChecksTool
    participant Checks as StepChecks
    participant Settles as LeadSettlesChecks
    participant Cards as ICheckCards
    participant Records as StepCheckRecords
    Lead->>Tool: settle_checks(card, choice, note, owners_answer)
    Tool->>Checks: LeadSettles(caller, card, choice, note, owners_answer)
    Checks->>Settles: WhyNot(step, caller, choice, note, owners_answer)
    alt run_again or send_back
        opt the owner was asked and answered in the lead's tab
            Settles->>Records: OwnerAnswered, so his question leaves Waits for you
        end
        Settles->>Cards: LiftPause(builder)
        opt send_back
            Settles->>Cards: Tell(builder, the lead's note, and start it)
        end
        opt run_again
            Checks->>Checks: Asked(builder), so the next pass starts
        end
    else ask_owner
        Settles->>Records: AskOwner(why), so Waits for you shows it in the lead's words
    end
```

Before a pass starts, `StepTestChanges` has git compare the step's commits with the commit its branch was made from, and
`TestChanges` reads the tests on both sides: C# with NUnit, xUnit or MSTest (`CSharpTests`), and JavaScript or TypeScript with
jest or vitest (`ScriptTests`). An assertion or a test deleted, an assertion loosened, and a test newly skipped are each a
finding of the kind `TestWeakened`, which `CheckTools` refuses from a reviewer.

`CSharpTests` is in Infrastructure and reads C# with the compiler's own parser. `ScriptTests` finds its way by brackets and
strings, and checks that they all close. A file either cannot make sense of is named as not compared. So is one whose `#if`
conditions changed, or what is under them: which conditions hold depends on the build. Two assertions of one test that
change places across an `#if` already there are not told apart. A test newly skips when any part of it does: a row of data,
one of several tests of its name, or a place where it may skip itself, in its own body or in the shared code it runs: its
set-up, and what it calls in its file (`SharedCode`). Such a place is known by its code and the `if` round it, so moving one
between a test and its shared code changes nothing for a test that already had it. A test also had what code in other files
of the change held, when names lead to it from the test through the files as they were (`StopsAcrossFiles`): a helper it
called, a base class, the other half of a partial class, an attribute, the set-up of its namespace, or a hook in a script
with no test. Some routes are not followed, so a check moved from one into a test that had it is called a new skip: an
attribute or a set-up of the whole assembly, a `using` that renames a class, and in a script a default import or a function
renamed as it is exported again. Shared code that no test in its file runs is compared by itself, since the tests that run
it are in other files, and only for a skip that is new to the change. A call of a method named `Assert…`, `expect…` or
`assert…` is an assertion; other helpers are not known to be. Nor is a test seen to stop early by a `return`, an
`Assert.Pass()` or an `if` that never holds, a skip in a file of helpers that is new, a skip in shared code made
unconditional, or one skip exchanged for another.

```mermaid
sequenceDiagram
    participant SC as StepChecks
    participant TC as StepTestChanges
    participant SR as StepCheckRecords
    participant R as Review card
    participant CT as CheckTools
    SC->>TC: Of(step), off the window's thread
    TC-->>SC: weakened, expecting something else, not compared
    SC->>SR: Begin, then Compared
    SC->>R: brief: names compared-tests.md, with each weakened test by id, and accepted-spec.md
    R->>CT: record_review, with accepted_test_notes
    CT->>SR: Review
    SR->>SR: ComparedTests.Into: each weakened test with no accepted note is a finding
```

A test found again elsewhere in the change, with the same name or the same code and everything it asserted, was moved. An
assertion laid out another way is the same one, but the spaces in its strings count (`CodeText`). An
assertion that expects something else and is as strict is only listed for the reviewer. The builder answers a weakened test by
putting it back, or by a note in `implementation.md` that the test expected the wrong thing, or that it was moved unchanged and
where it is now, for a move Theseus did not see. The reviewer only accepts or refuses that note, and one accepted is not asked for
again in later passes. A move is accepted only for a test found deleted, with its file and name now: `MovedTest` refuses one
whose file is not in the step's worktree, has no test by that whole name, or is where the test was, and the reviewer reads it
there to see that it asserts the same. What could not be compared, another language or a
diff git could not make, is said in the review's comments, and settles nothing found before.

The reviewer compares the change with the spec the owner accepted. `AcceptedSpecTexts` keeps each accepted spec's text beside
its acceptance, so an edit to the file since changes nothing; where the text was not kept and the file has changed, the brief says
it is not available. What the spec did not ask for has kinds of its own: a refactor, a test disabled, a feature, and
duplicated code.

`StepCheckStart` writes the accepted text to `accepted-spec.md`, and what comparing the tests found to `compared-tests.md`
(`ComparedTestsForReview`), in the step's records, and names them in the brief, since a brief is given to a session on its
command line, which Windows limits. Once a step's work has landed there is nothing to compare it with, so what was found
stands until the reviewer, checking on the primary branch, names it in `fixed_since` with the commit that put the test back.
When the branch takes another commit after landing, or takes the primary in, its base moves on. A weakening still open is
therefore also looked for from the commit it was found from (`EarlierComparisons.OpenFrom`), and is settled only when
nothing found from there is about the same test and the same original assertion, however that assertion or its test is
written now.

Work can also land between two passes, so that no pass has seen it. A step's work has landed when a commit an earlier pass
looked at is in the branch's base, and may have landed when that commit was rewritten and is no longer in the branch. The
tests are then compared from every earlier pass's base too. What is weaker since then and is no finding is listed for the
reviewer, and said in the review, because it may be other work that landed with the step's (`Landed`). When no earlier pass
could compare anything, the review says that this work was not compared. Theseus cannot tell that a step landed work before
its first pass, since no pass looked at a commit of it, nor that work landed as a squash while the branch still has the
commits squashed.

A Tests card's result is held against what Theseus recorded it running ([Locks](locks-guards-and-tool-server.md#recorded-runs)).
`CheckTools` makes a `TestsClaim` of the result and the card's `RecordedRuns` since the pass before, and refuses it with its
`Disagreement`. `RecordedSuite` counts the latest run of each command, in each folder, on the tested commit with no file changed, and counts a
test that two commands ran once; a run that broke off stands until its command is run again, a later run covers the tests it is known to have run, or a run
names it with `--replaces`, and then it is among the `Notes` the user reads. Commands with no result file are `Uncounted`,
and make the recorded counts the least the report may give. What is kept is the half with
its `RecordedTests` beside it, null when nothing was recorded, and `CheckHistory.RecordedBesideReported` puts the two side by
side for the report window once the review has passed. A hidden scenario is a `RecordedScenario`, from the exit codes of its
commands; the verdict may be worse than the record and never better, and its `Note` counts the runs that failed before the same
command passed on the same commit.

A failing test counts against the step only if it passes on the step's base commit. `TestsBrief` has the tester run each one
there, in its scratch worktree, and `CheckTools` refuses a failing run that names neither a base commit, other than the one
tested, nor why it could not be run. What fails there too is a `BaseFailure` of the `TestsHalf`, left out of `Failed`, so the
pass can settle; `StepCheckEnd` tells the project's lead of each such test the first time a pass of the step finds it.

What a pass finds in work that has landed, and each test that fails on the base commit, reaches the lead only if it
still holds on the primary as it now stands, since the commit checked may be days behind it. The briefs have the
reviewer and the tester check each there before recording it, and `CheckTools` refuses one recorded without that commit
(`PrimaryCommit`), or, for tests, why it could not be run there. What is fixed there is a `FixedSince` of its half, with
the commit that fixed it: it counts for nothing and nobody is told of it. What was not checked there, such as a half
recorded before the work landed, is told to the lead as not checked again.

A step whose work is over never pauses its builder nor asks the owner about its checks. `FinishedSteps` says it is over when
its branch has landed in the primary, or its latest report said done and no session was started and no work handed to it
since. `StepChecks` looks as each pass ends, as a report arrives and every minute, taking one thing at a time for each step.
A pass still running finishes; what it finds in landed work goes to the project's lead, unless the card's session goes on
without having reported (`FinishedStep.GoesOn`): having landed a part, it is given the findings to fix, however many passes
it has had, and is told when a stalled pass is closed. Checks that gave up,
stalled, or were left unsettled by a report are closed by `StepCheckRecords.Close`, which keeps why in `checks-pass.json`,
with any half already in, and takes no late half. Meanwhile `PieceCard.IsWorkOver` keeps their wait from showing. Closed checks never count as converged, so `ReportGate` gives the step's report
to the owner, and its wait and Report window say that they were not settled and what was last found.

A finished pass is marked untold in `checks-pass.json` until `StepCheckEnd` has acted on it, once:
when telling fails it stays untold, and the minute's look tries again, up to three times in a run of Theseus,
after which a step whose work is over has its checks closed, so its report reaches the owner. Whatever takes the step's
next turn, the pass's end, a request for another pass or the minute's look, acts on an untold pass first, so no result is
skipped, even across a restart. Its scratch worktree is removed after, so one that is held keeps nobody from being told.
The tester's session holds it open until it ends, so while that runs the worktree is left for a later look, and a next pass
waits up to a minute for it. When it cannot be made, `StepCheckStart` starts the review, not the tests, and stalls the pass with why.

While the board shows its archive it holds no current card, so none can be told anything and every one reads as not
running. `StepChecks` then tells no result and closes nothing (`IsArchiveShown`), and the first look after acts on both.

A check card's plan is written once and whole: its brief as the prompt and, as its folder, the step's own worktree for a reviewer and its scratch
worktree for a tester, falling back to the building card's folder only when the step has none. The plan store ignores a plan with no prompt,
so a card planned first and briefed later disappears from the board at the next refresh. A plan left unreadable under a
check card's own key is planned again under that key. When a card cannot be made or started, `StepCheckStart` marks the
pass stalled in `checks-pass.json` with the reason and throws, and `StepChecks` logs every failure. The reason is that start's
own: `StartRefusals` forgets the card's earlier refusal as the start is asked, and is read after it. A tab refused after the pass
has gone on gives the same reason through `PieceCard.StartFailure`. A pass under way is
also stalled when a half that has not reported has no card, or a card neither running nor starting
(`PieceOfWork.ChecksStalledBecause`). A stalled pass is a "checks stalled" wait with Start again, which asks for the pass
again and keeps its number, and Clear the pass, which drops it; `StalledChecks` runs both, and gives the step's box
their buttons and Independent check….

A step that gives up is paused by its checks, and that pause is the one fact: `PieceOfWork.AsksAboutStuckChecks`, its
Verify stage and its "checks stuck" wait all read the card's hold (`PieceCard.IsPausedByChecks`), never the records, so
however the pause ends, the wait ends with it. `UnsettledChecks` is what the wait says: what was last found, whether it has
been fixed since, from the commits the worktree has had since the last pass, and what to do. `StepChecks` counts those
commits (`CommitsSinceCheck`) as the pass ends and at each look.

`StuckChecks` runs the owner's four answers, and each ends the pause. Run review and tests again asks for another pass at
once. Accept as it stands closes the checks with his reason and tells the builder to finish. Send back with a note gives
the builder his note. Those two put the pause back when no session got the instruction, so the question is never lost.
They wait for a session that is still closing to end, since it would never read them. All three are off, with the reason,
while something else holds the card (`CheckHolds.OnceLifted`). Stop the card replaces
the pause with the owner's own, which a session can lift only by asking him; no session can replace the checks' pause
with its own. Run again and Send back also record in `checks-pass.json` how many
passes the step was let past (`PassInProgress.LetRunOnAfter`), so `CheckHistory.HasGivenUp` stays false until a later pass
finishes unsettled.

What keeps Theseus from starting a step's checks is a `ChecksHold`, read by `CheckHolds` from the board, the settings and
the launcher: its `Reason` names the card or its project in plain words and, where the owner can lift it (the card
archived, blocked, paused or stopped by him, or its project stopped), says how. `StepChecks` logs the reason when it
starts nothing. Start again never overrides the owner: while a hold stands its button is off, on the Waits line and the
step's box, with the reason in its place. Only the owner's own hold (`OwnerHold`) reaches the piece, as
`PieceCard.ChecksHeld`: a pass with nothing running under it waits on him and is not stalled
(`PieceOfWork.ChecksHeldBecause`), so it is in no Waits line and its box offers Clear the pass; when he lifts the hold, a
pass nothing starts is stalled again. A pass under way on a finished step, its report accepted, its objective done or its
card moved on to another piece, is a leftover (`PieceOfWork.HasLeftoverChecks`): not stalled, not under way, and shown
nowhere. Starting a pass makes and starts up to two cards, each asking for a refresh; `RefreshBatch` holds them back and
reads the board once at the end.

### The project view

```mermaid
classDiagram
    class ProjectViewModel {
        +ProjectOverview Overview
        +Waits
        +Tabs
        +Phases
        +Rounds
        +Filter
        +bool IsGroupedByObjectives
        +Build(reading, pieces, links, tabs, ...)$ ProjectViewModel
    }
    class ProjectViewBuilder {
        +Fill(source) bool
    }
    class ProjectViewSource
    class ProjectTabViewModel
    class PhaseHeadingViewModel {
        +Rollup Rollup
        +string ExitGate
    }
    class ObjectiveHeadingViewModel {
        +Rollup Rollup
        +Criteria
    }
    class RoundViewModel
    class RoundWorkGroupViewModel
    class PieceNodeViewModel {
        +PieceStatus Status
        +Actions
    }
    class StageNodeViewModel {
        +MenuItems
    }
    class CriterionViewModel
    class IProjectCommands {
        <<interface>>
    }
    ProjectViewModel ..> ProjectViewBuilder : fills through
    ProjectViewBuilder --> ProjectViewSource
    ProjectViewBuilder --> IProjectCommands
    ProjectViewModel *-- "many" ProjectTabViewModel
    ProjectViewModel *-- "many" PhaseHeadingViewModel : by objectives
    ProjectViewModel *-- "many" RoundViewModel : by flow
    PhaseHeadingViewModel *-- "many" ObjectiveHeadingViewModel
    ObjectiveHeadingViewModel *-- "many" CriterionViewModel
    ObjectiveHeadingViewModel *-- "many" PieceNodeViewModel
    RoundViewModel *-- "many" RoundWorkGroupViewModel
    RoundWorkGroupViewModel *-- "many" PieceNodeViewModel
    PieceNodeViewModel *-- "many" StageNodeViewModel
```

The view shows one project at a time, chosen from a strip of tabs. Its top shows the overview sentence, the phase strip,
counts by state and what waits for the user. The body is grouped by objectives (phases, objectives with their criteria,
and the pieces serving each) or by flow (rounds, and in each round the pieces grouped by objective). Each piece is a row
of stage boxes, and each box offers the actions that fit its state. `ProjectViewBuilder` keeps the existing view models
when it rebuilds, so folds and selection survive a refresh. The actions are delegates gathered in one `IProjectCommands`
built by the shell, so a stage box can accept a spec or start a card without knowing the shell.

### Measures

```mermaid
classDiagram
    class MeasuresViewModel {
        +Summary
        +Weeks
        +Steps
        +ExportCommand
        +ReadAsync(pieces, sentBack) Task
    }
    class ProjectMeasures {
        +Steps
        +Weeks
        +int LeftOut
        +AveragePasses
    }
    class StepMeasures {
        +Passes
        +SentBack
        +CameRight
        +Findings
    }
    class WeekMeasures
    class FindingCounts {
        +Of(kind) int
        +string Words
    }
    class MeasuresCsv {
        +string Text
    }
    ProjectViewModel *-- MeasuresViewModel
    MeasuresViewModel --> ProjectMeasures
    MeasuresViewModel ..> MeasuresCsv : exports
    MeasuresCsv --> ProjectMeasures
    ProjectMeasures *-- "many" StepMeasures
    ProjectMeasures *-- "many" WeekMeasures
    StepMeasures --> FindingCounts
    StepMeasures --> "many" CheckPass
    StepMeasures --> "many" SentBack
```

The Measures tab reads nothing of its own: the passes are on each `PieceOfWork`, read with the project, and the
send-backs are in `SentBackBook`'s history. `ProjectMeasures` turns them into figures per step and per week. A send-back
names its project and step, so it stays with the step after its card moves on; one that names no step counts for its
card's current piece. A step has come right at its first clean pass, whatever later passes found.

### The All projects view

```mermaid
classDiagram
    class KanbanViewModel {
        +KindFilters
        +Columns
        +Rows
    }
    class KanbanColumnViewModel
    class KanbanRowViewModel {
        +KanbanProjectSource Source
        +Cells
    }
    class KanbanProjectSource {
        +ProjectViewModel View
    }
    class KanbanCellViewModel {
        +Cards
    }
    class KanbanCardViewModel {
        +PieceNodeViewModel Box
        +KanbanColumn Column
        +SessionCard
        +Size
    }
    class ObjectiveTally {
        +States
        +WaitingOnOwner
        +UnderWay
    }
    class KanbanColumn {
        <<enumeration>>
        Research
        Spec
        Plan
        Build
        Verify
        Review
        Lessons
        Done
    }
    class KanbanPlacement {
        +ColumnOf(piece) KanbanColumn
    }
    class KanbanFilter {
        +bool RunningOnly
        +Kinds
    }
    KanbanViewModel *-- "many" KanbanColumnViewModel
    KanbanViewModel *-- "many" KanbanRowViewModel : one per project
    KanbanViewModel --> KanbanFilter
    KanbanRowViewModel --> KanbanProjectSource
    KanbanProjectSource --> ObjectiveTally
    KanbanRowViewModel *-- "many" KanbanCellViewModel
    KanbanCellViewModel *-- "many" KanbanCardViewModel
    KanbanCardViewModel --> PieceNodeViewModel
    KanbanPlacement ..> KanbanColumn
```

The All projects view is a kanban: one row per project, one column per stage. Each card is a piece of work, and it
reuses the piece's view model from that project's view, so its actions are the same. `KanbanPlacement` in the model
puts a piece in the column of its current stage; the implement stage shows as Build and the compound stage as Lessons.
A piece that owes its lessons sits in Lessons, whatever its records say.
A row's header adds `ObjectiveTally`, where its objectives stand. A card names the session
doing its stage, `PieceOfWork.StageSession`, offers Focus for it, and is Collapsed, Expanded or All details
(`KanbanCardSize`), the last showing its objective, stages, what its session is doing and who acts next; each card's
size is kept in `KanbanLayout` per project. A collapsed column is a strip with its icon, name and count, and
**Reset columns** returns every column to the default layout.

### The overview report

```mermaid
classDiagram
    class OverviewDesk {
        +OpenAsync(request)
        +BriefFor(request) string
    }
    class OverviewReport {
        +Make(request) OverviewMade
        +NotesBrief(request) string
    }
    class IOverviewRecords {
        <<interface>>
    }
    class OverviewRecordFiles
    class OverviewPdf {
        +SaveAsync(made, title, cancellation) path
    }
    class IDiagramDrawing {
        <<interface>>
    }
    class IPdfPrinting {
        <<interface>>
    }
    class KeptDiagramDrawing
    class EdgePdfPrinting
    class DiagramCollection
    class OverviewNotes
    OverviewDesk --> OverviewReport
    OverviewDesk --> OverviewPdf
    OverviewReport --> IOverviewRecords
    IOverviewRecords <|.. OverviewRecordFiles
    OverviewReport ..> DiagramCollection
    OverviewReport ..> OverviewNotes
    OverviewPdf --> IDiagramDrawing
    OverviewPdf --> IPdfPrinting
    IDiagramDrawing <|.. KeptDiagramDrawing
    IPdfPrinting <|.. EdgePdfPrinting
```

The overview report is for a reader new to the project, made fresh each time from the file, the board and the
project's records. It quotes the file's own sections, lays out phases and objectives with their criteria, ticks and
reports, and collects every diagram in the project's documents once. Prose that code cannot write comes from
`overview/notes.md`, written by a session from `NotesBrief`. The PDF is printed offline by headless Edge, behind two
ports, so the report itself is tested without a browser.

## States

### Reading a project file

```mermaid
stateDiagram-v2
    [*] --> Readable: parses, method kit current
    [*] --> Pinned: Kit names an older method
    [*] --> Unreadable: missing parts, cannot parse
    Readable --> Unreadable: the stored plan is damaged
    Unreadable --> Readable: the file fixed and imported, or the plan restored
    Pinned --> Readable: Kit line updated
    Readable --> Readable: changed
```

Only a readable project has pieces, gates and a view. A pinned or unreadable one shows as a dimmed card with its
problem; its members are remembered, so its cards stay in it while it is broken.

### The spec gate

```mermaid
stateDiagram-v2
    [*] --> NotReached: no spec written
    NotReached --> Waiting: spec.md or fix.md written
    Waiting --> ReportedWaitingForConfirmation: session reports the user accepted it in the terminal
    ReportedWaitingForConfirmation --> Passed: the user confirms on the board
    Waiting --> Passed: the user accepts this version
    Passed --> ChangedSinceAccepted: the spec text changes
    ChangedSinceAccepted --> Passed: the user accepts the new version
    ChangedSinceAccepted --> ReportedWaitingForConfirmation: session reports the new version accepted
```

The gate belongs to the user. A session can only report that the user accepted in its terminal; the board then asks
the user to confirm. Any edit to the spec reopens the gate, because the acceptance names the hash of the text accepted.
`GateState` also has NoEvidence and Skipped, used by the verify stage's evidence gate.

### One stage of a piece

```mermaid
stateDiagram-v2
    [*] --> ToDo: no record file
    [*] --> Done: record file written
    ToDo --> Busy: the card's session said now_at this stage
    ToDo --> WaitingOnYou: next stage to do, session needs an answer
    ToDo --> Stuck: next stage to do, card blocked
    ToDo --> WaitingOnYou: spec gate waiting or changed
    ToDo --> Checking: verify, checks under way
    Checking --> Done: checks converged and evidence passes
    Checking --> Stuck: checks gave up, or evidence failed
    WaitingOnYou --> Done: gate passed
    Busy --> Done: record file written
    ToDo --> HandedOn: the piece moved to another card
    ToDo --> NotNeeded: skipped with a reason
```

A stage's state is worked out on each read, never stored. It starts from the records on disk; the spec stage takes its
state from the spec gate, and the verify stage from the checks and the evidence block. The card's live session is laid
over the piece it works: Busy only on the stage it named with `now_at`, and a session that needs the user, or a blocked
card, marks the next stage still to do. Other states (done with no record, records elsewhere, not in the project) come
from where the records are.

### The end of a piece

How a feature or a bug comes to be Done, once its work is over:

```mermaid
stateDiagram-v2
    state "Work over" as Over
    state "Lessons owed" as Owed
    [*] --> Over: report accepted, objective Done, or only Lessons left
    Over --> Done: lessons written or skipped
    Over --> Done: not asked for lessons
    Over --> Owed: neither
    Owed --> Done: lessons.md written
    Owed --> Done: skipped, with a reason
```

`PiecesOfWork` gives each piece its `PieceLessons`: the file, or the reason the stage was skipped. A piece is asked for
lessons when it is a feature or a bug of a project file, newer than the kit, and `DoneBeforeLessons` does not hold it.
That store notes, in `done-before-lessons.json`, the pieces of each project that were done at the project's first
reading, and a project it has not noted is asked for nothing. It is read in the background with the other project
stores, noted only once the cards and the links are on the board, because without them accepted work looks unfinished,
and written in the background. The window asks it and notes in it without waiting while the file is read: until then
nothing is asked for and nothing is noted. When its file cannot be read, nothing is asked for lessons and the file is left alone.

`PieceStatus` gives the Lessons owed state to the piece as a whole, never to a stage. `PieceActions` makes the
**✎ Lessons** link that the box and the All projects card share. `RecordsOpening` reads the records, or a proposal's brief, in the background
before the Records window opens on them.

### A start request

```mermaid
stateDiagram-v2
    [*] --> Pending: a session starts a card the user paused
    Pending --> Pending: asked again, updated
    Pending --> Allowed: the user allows, and the card launched
    Pending --> Refused: the user refuses
    Pending --> Lapsed: the card or the requester changed
    Allowed --> [*]
    Refused --> [*]
    Lapsed --> [*]
```

The user's pause is theirs to lift. A session in the project may ask, and the answer goes back to it through its
events; an allowed request is marked Allowed only once the card has launched, otherwise the pause is put back.

### A project's run state

```mermaid
stateDiagram-v2
    [*] --> Idle: no card running
    Idle --> Running: Start, cards launched
    Running --> Stopped: Stop, running cards remembered
    Stopped --> Running: Start brings the remembered cards back
    Running --> Closed: Close, cards stopped, duties paused
    Stopped --> Closed: Close
    Closed --> Archived: Archive, cards archived
    Running --> Archived: Archive
    Closed --> Idle: Reopen, duties resumed
    Archived --> Idle: Reopen, cards restored
```

Stopped is remembered in settings as the cards that were running, so Start resumes the same work. Closed and Archived
are held in settings by `ProjectClosures`, which every start checks, so no duty, check or session can start a card of
a closed project.

## The scenarios step by step

### A change on disk reaches the board

```mermaid
sequenceDiagram
    participant Disk as project folder
    participant Watch as ProjectFolderWatcher
    participant Reads as BackgroundProjectReads
    participant Repo as StoredProjects
    participant Reader as ProjectFileReader
    participant Shell as ShellViewModel
    participant Set as ProjectSet
    Disk->>Watch: a file changes
    Watch->>Reads: Changed(change), after half a second of quiet
    Reads->>Reads: MarkStale(change), Request(folder)
    Reads->>Repo: ReadAll(folder), on a worker thread
    Repo->>Repo: import a home it does not know, and write project.md back if it was changed
    Repo->>Reader: Read(name, the stored plan as Markdown)
    Reader-->>Repo: ProjectFileReading
    Repo-->>Reads: readings, with each workstream's records
    Reads->>Reads: Kept: piece ids and remembered members saved, on the worker thread
    Reads->>Shell: Changed, posted to the UI thread
    Shell->>Shell: RefreshInBackground, projects step
    Shell->>Set: new ProjectSet(readings, members, board facts)
    Shell->>Shell: build each view, kanban, waits
```

The watcher waits for half a second of quiet, and at most one and a half seconds, so a burst of writes is one read.
Reads run off the UI thread; only the projects step of the refresh, on the UI thread, joins them to the board.
A project changed while a read is under way keeps the change, as the read may have begun before it, and is read again.

### The user edits the plan from the view

```mermaid
sequenceDiagram
    actor User
    participant View as ProjectViewModel
    participant Shell as ShellViewModel
    participant Bg as ProjectChangesInBackground
    participant Writes as ProjectFileWrites
    participant Repo as StoredProjects
    participant Proj as Project
    participant Reads as BackgroundProjectReads
    User->>View: tick a criterion, add an objective or a row
    View->>Shell: EditProject(project, change, done)
    Shell->>Bg: Change(project, change, changed, failed)
    Bg-->>User: the window is free again, the busy line says Saving
    Bg->>Writes: Write(reading, change), on a worker thread
    Writes->>Repo: Change(latest reading, change)
    Repo->>Proj: change
    alt made and saved
        Repo->>Repo: write project.md out
        Bg->>Shell: on the window's thread: show the reading as written
        Shell->>Reads: Replace(reading)
        Shell->>User: Notice(done), then what follows the change
    else refused, or not saved
        Repo-->>Bg: ProjectEditRefusedException
        Bg->>Shell: on the window's thread: failed(why)
        Shell->>User: Warn(project, why), and the view drawn again
    end
```

Every write, from the user or from a session, goes through one writer, `ProjectFileWrites`, which makes each project's
writes one at a time; writes to two projects never wait for each other. Until the board's reading shows a write, the
writer gives the reading as written, so a second edit is checked against the plan as just changed and a tool's next
call sees it. Neither kind of edit runs on the window's thread. The user's edits run on a worker thread, and what
follows (the notice, a card put in the project, the cleared-up cards put back) runs on the window's thread once the
change is saved. A session's edits run on the tool's own thread, so a slow disk holds the tool and not the window, and
the window replaces the reading once it is free. Starting a project and Convert to project add their first row the same
way, and so does accepting a report, which ticks what it delivered.

### A session ticks a criterion

```mermaid
sequenceDiagram
    participant CC as Claude Code session
    participant Handler as McpHandler
    participant Tools as ProjectTools
    participant Shell as ShellViewModel
    participant Writes as ProjectFileWrites
    participant Repo as StoredProjects
    participant Disp as Dispatcher
    participant Proj as Project
    participant Events as PieceEvents
    CC->>Handler: tick_criterion(objective, criterion, text, evidence)
    Handler->>Tools: Call(name, session, arguments)
    Tools->>Tools: MemberOf(card), ProjectReadingOf(project)
    alt not a member of a readable project
        Tools-->>CC: refused, nothing to record against
    else
        Tools->>Shell: ChangeProjectFromTool(project, change), on the tool's thread
        Shell->>Writes: Write(reading, change), one at a time
        Writes->>Repo: Change(latest reading, change)
        Repo->>Proj: TickCriterion(...)
        alt refused: no evidence, or the criterion no longer reads as shown
            Proj-->>Tools: ProjectRefusal
            Tools-->>CC: refused, in ProjectRefusalWords
        else not saved
            Repo-->>Tools: refused, and why
            Tools-->>CC: refused, and why
        else saved
            Shell->>Disp: Post(show the reading as written)
            Tools->>Events: Criterion(project, objective, index, ticked, card)
            Tools-->>CC: ticked
        end
    end
```

Sessions never write the plan by hand: they call a tool, and the tool writes through the same path as the
user, one write at a time for each project. The writes wait for each other and never for a reader: `Latest` takes only the short lock
over the readings as written, so the window's thread never waits for a write on a slow disk. A criterion's text must match the plan's, so a session cannot tick the wrong
one after it has moved.

### A session says which stage it is at

```mermaid
sequenceDiagram
    participant CC as Claude Code session
    participant Tools as ProjectTools
    participant Calc as StageCalculator
    participant Book as StageReportBook
    participant Checks as StepChecks
    CC->>Tools: now_at(stage, doing)
    Tools->>Calc: PipelineFor(objective pipelines, record files)
    Tools->>Calc: StagesOf(pipeline)
    alt not a stage of this piece
        Tools-->>CC: refused, names its stages
    else doing starts with skipped
        alt Spec or Verify
            Tools-->>CC: refused, only the owner or the checks pass these
        else
            Tools->>Book: Skip(project, piece, stage, reason, now)
            Tools-->>CC: recorded as skipped
        end
    else
        Tools->>Book: Report(card, SessionStageReport)
        opt Verify or Review
            Tools->>Checks: ChecksAsked(card)
        end
        Tools-->>CC: recorded
    end
    Book-->>Tools: Changed, the board refreshes
```

`now_at` is how a card's stage box shows Busy, and what the standup and time reports name. Saying Verify or Review is
also what starts the checks of a coding step.

### A project file does not read

```mermaid
sequenceDiagram
    actor User
    participant Reads as BackgroundProjectReads
    participant Shell as ShellViewModel
    participant Update as ProjectUpdate
    participant Plans as PlanStore
    Reads-->>Shell: reading Unreadable, with the problem
    Shell->>Shell: dimmed project card, members kept
    User->>Shell: Update the project file
    Shell->>Update: Refusal(project, cards, updater running)
    alt a card of the project is running, or the updater is
        Update-->>Shell: why not
        Shell->>User: Warn
    else
        Shell->>Plans: Write(updater card for the folder and problem)
        Shell->>Shell: StartForSession(updater card)
        Note over Shell: the card shows Updating until the file reads
    end
```

A file that cannot be imported is never guessed at. Theseus offers an updater card, a session briefed with the file's problem that
works in the project's folder, and refuses while any card of the project is running, so nothing works from a half
fixed plan.

### A stored plan does not read

```mermaid
sequenceDiagram
    actor User
    participant Reads as BackgroundProjectReads
    participant Shell as ShellViewModel
    participant Recovery as ProjectRecovery
    participant Repo as StoredProjects
    Reads-->>Shell: reading Unreadable, its condition Unreadable
    Shell->>Recovery: Offer(card, reading)
    User->>Recovery: Retry, Restore backup or Import again
    alt Restore backup
        Recovery->>Repo: RestoreBackup(reading), off the UI thread
    else Import again
        Recovery->>Repo: ImportAgain(reading), off the UI thread
    end
    Recovery->>Reads: MarkStale(project), Request(folder)
```

While a stored plan does not read, nothing writes its `project.md`, so the file is there to import again. The damaged
plan is kept aside once, not at every read, and is read again only once its file has changed. Restore backup and Import
again are refused on a plan that reads. Import again moves the damaged plan aside before saving, so the last good backup
stays as it was.

### The projects move into the store

```mermaid
sequenceDiagram
    participant Start as the numbered migrations
    participant Move as ProjectsIntoStore
    participant Intake as ProjectIntake
    participant Import as ProjectFileImport
    participant Check as ImportCheck
    participant Store as ProjectDocumentRepository
    Start->>Move: Move(projects folder)
    loop each home folder with a project.md
        Move->>Intake: Take(home)
        Intake->>Store: list it as being brought in
        Intake->>Import: read project.md
        Import->>Check: every fact and line is still there
        alt it is
            Import->>Import: keep a copy of project.md as it was
            Intake->>Store: Save(project), then list it as moved
        else it is not, or the file does not read or cannot be opened
            Intake->>Store: list it as not moved, with the reason
        end
    end
```

A home is listed before it is brought in and marked when it has been, so a start that dies part way carries on at the
next under the same id, and one already in is left alone. A project that was not moved
is tried again when it is read after its `project.md` has changed, and the file is left as it is. A file that cannot be
opened at the first start is passed over, so it never stops Theseus starting. `project.md` is first written out when the
board reads the project, not by the migration.

### Creating a project

```mermaid
sequenceDiagram
    actor User
    participant Shell as ShellViewModel
    participant Starter as ProjectStarter
    participant Leads as NewLeads
    participant Plans as PlanStore
    participant Row as ProjectFirstRow
    User->>Shell: New project
    Shell->>User: AskNewProject()
    User-->>Shell: NewProjectDetails
    Shell->>Starter: Refusal(projects folder, name)
    alt no projects folder, or the name is taken
        Shell->>User: Warn(why)
    else
        Shell->>Starter: Start(folder, details)
        Starter-->>Shell: the project's home, with project.md
        Shell->>Shell: GrantAtStart, branch rules
        Shell->>Leads: Make(project, title, home), in the background
        Leads->>Plans: AddNew(lead card, taken keys)
        Leads->>Row: Add(home, project, lead, repos)
        Leads-->>Shell: NewLead, on the window's thread
        Shell->>Shell: StartMany(lead)
    end
```

Theseus starts what it makes: a new project gets a lead card, already in the file's workstreams table and started, so
the project has a session to shape its plan from the first minute. Starting a project that already has a workstream makes no
second lead.

### Starting and stopping a project

```mermaid
sequenceDiagram
    actor User
    participant Shell as ShellViewModel
    participant Run as ProjectRun
    participant Start as ProjectStart
    participant Stop as ProjectStop
    User->>Shell: Start on a project
    Shell->>Run: Start(ProjectOnBoard)
    alt no card to start and no lead
        Run->>Shell: notice, the start plan's tooltip
    else needs a lead
        Run->>Shell: makeLead(project)
    else
        Run->>Start: Keys, Skipped
        Run->>Shell: start(cards)
        Shell->>Shell: StartMany(cards, trigger StartProject)
        Run->>Shell: notice, not started and why
    end
    User->>Shell: Stop on a project
    Shell->>Run: Stop(ProjectOnBoard)
    Run->>Run: Remember, the running cards
    Run->>Stop: Keys
    Run->>Shell: stop(keys), each card's stop request
```

The start plan comes from the pieces: which card works the current piece of each open objective, which are finished,
blocked or waiting, and why each skipped one is skipped. Stopping remembers what was running, so the next Start resumes
the same work instead of starting every card.

### Closing a project and reopening it

```mermaid
sequenceDiagram
    actor User
    participant Shell as ShellViewModel
    participant Closing as ProjectClosing
    participant Run as ProjectRun
    participant Duties as DutyBook
    participant Settings as SettingsStore
    User->>Shell: Close or Archive
    Shell->>Closing: Close(project, kind)
    Closing->>Closing: Plan, what runs and what stops
    Closing->>User: confirm(caption, question, action)
    alt Cancel
        Closing-->>Shell: false, nothing closed
    else
        Closing->>Run: stop the project
        Closing->>Shell: StopCards(members running outside its plan)
        Closing->>Duties: Pause(each of its duties)
        Closing->>Settings: Write(ProjectClosures.Close)
        Closing->>Shell: archive due cards, when archiving
    end
    User->>Shell: Reopen from Archived
    Shell->>Closing: Reopen(name, title)
    Closing->>Settings: Write(ProjectClosures.Reopen)
    Closing->>Duties: Resume(the duties it paused)
    Closing->>Shell: restore(archived cards)
```

Closing asks once, naming what runs and what stops. It pauses only the duties it can resume, and remembers which, so
reopening puts back exactly what closing took away and nothing the user paused by hand.

### Accepting a spec on the board

```mermaid
sequenceDiagram
    actor User
    participant Spec as SpecWindowViewModel
    participant Shell as ShellViewModel
    participant Store as SpecAcceptanceStore
    participant Reported as ReportedAcceptanceStore
    participant Desk as ReportDesk
    participant Events as PieceEvents
    participant Tells as SessionTells
    User->>Spec: Accept spec
    Spec->>Shell: AcceptSpecConfirmed(spec)
    Shell->>Store: AcceptIfConfirmed(spec, ConfirmAcceptSpec, now, question, by, how)
    Store->>User: confirm, naming the card it reaches
    alt Cancel
        Store-->>Shell: false
    else accepted
        Store-->>Shell: true, SpecAcceptance stored
        Shell->>Reported: Remove(project, slug)
        Shell->>Desk: SpecAccepted(card)
        Shell->>Events: SpecAccepted(project, slug)
        Shell->>Tells: Tell(card, carry on to the plan)
        alt the card's session is running
            Tells-->>Shell: told with its next turn
        else not running
            Shell->>Shell: StartMany(card with the instruction)
        end
    end
```

The acceptance names the version accepted, and the card is told at once: with its next turn if its session is
running, or by starting it with the instruction to carry on to its plan.

### A session reports the spec accepted in its tab

```mermaid
sequenceDiagram
    actor User
    participant CC as Claude Code session
    participant Gates as DiagramCheckedSpecGates
    participant Shell as ShellViewModel
    participant SG as SpecGates
    participant Reported as ReportedAcceptanceStore
    CC->>Gates: gates()
    Gates->>Shell: GatesFor(card), on the UI thread
    Gates->>Gates: FaultsIn(spec text)
    Gates-->>CC: the gate's state, and any diagram that does not draw
    User->>CC: accepted, in the tab
    CC->>Gates: accept_spec(slug, version, the user's words)
    Gates->>Shell: ReportAcceptance(card, slug, version, words), on the UI thread
    Shell->>SG: WhoMayReport(project, own slug, role, slug)
    alt another card's spec, or already accepted
        SG-->>CC: refused, and why
    else version does not match the spec on disk
        SG-->>CC: refused
    else
        Shell->>Reported: Report(ReportedAcceptance)
        Shell->>User: confirm it on the board
        Note over User,Shell: the wait shows, and confirming it accepts the spec quoting the words
    end
```

A session can never pass the user's gate. It can report what the user said, for the exact version on disk, and the
board turns that into a wait the user confirms with one press. `gates` also tells the session when a diagram in its
spec does not draw, so it can fix the spec before asking; the user can still accept it.

### Sending a spec back

```mermaid
sequenceDiagram
    actor User
    participant Spec as SpecWindowViewModel
    participant Shell as ShellViewModel
    participant Desk as ReportDesk
    participant Sent as SentBackBook
    User->>Spec: Send back, with a reason
    Spec->>Shell: RejectSpec(spec, reason)
    Shell->>Desk: SendBackSpec(spec, reason)
    Desk->>Sent: Add(SentBack)
    Desk->>Shell: Deliver(card, instruction)
    Shell-->>User: Notice, what the card was told
```

The card that wrote the spec is told the reason, with its next turn or in its next opening, and the card shows that it
has work sent back until it answers.

### Checking a coding step

```mermaid
sequenceDiagram
    participant Builder as builder session
    participant Tools as ProjectTools
    participant Checks as StepChecks
    participant Start as StepCheckStart
    participant Cards as BoardCheckCards
    participant Rev as reviewer and tester sessions
    participant CT as CheckTools
    participant Ending as StepCheckEnd
    Builder->>Tools: now_at(verify)
    Tools->>Checks: Asked(builder)
    opt the last finished pass is still untold
        Checks->>Ending: Run(step, finished), and no new pass begins
    end
    Checks->>Start: Run(step), on the UI thread
    Start->>Cards: CardFor(reviewer, brief), CardFor(tester, brief)
    Start->>Cards: Start(each, its brief for pass n)
    alt a card cannot be made or started
        Start->>Start: Stall(why), throw
        Checks->>Checks: log the failure
    end
    opt the step has landed, or a test fails on the base too
        Rev->>Rev: check it again on the primary as it now stands
    end
    Rev->>CT: record_review, record_tests, with what is fixed since
    CT->>CT: the second half completes the pass
    CT->>Checks: PassFinished(builder)
    Checks->>Ending: Run(step, finished)
    opt a test fails on the base too, or the step has landed
        Ending->>Cards: TellLead(builder, the project's defects that still hold)
    end
    alt clean
        Ending->>Cards: Tell(builder, finish, merge, report back)
    else findings, under five passes
        Ending->>Cards: Tell(builder, fix these, then now_at review)
    else findings, and the step has landed, or has reported back and gave up
        Ending->>Cards: Tell(builder, nothing here is yours to fix)
        Ending->>Cards: LiftPause(builder), its checks closed
    else five passes, not converged
        Ending->>Cards: TellLead(builder, what was last found, settle_checks)
        Ending->>Cards: Tell(builder, wait for the lead)
        Ending->>Cards: Pause(builder, reason)
    end
    loop every minute, and as a report arrives
        Checks->>Ending: CloseIfIdle(step, finished, is each card running)
        opt its work is over and nothing will settle its checks
            Ending->>Cards: LiftPause(builder), TellLead(what was last found, when it landed)
            Ending->>Cards: Tell(builder, its pass was closed), when its session goes on
        end
    end
```

The builder never checks its own work. Its reviewer and tester are separate cards, started with their briefs, the
tester in a scratch worktree, and each records its half with a commit, so a pass is tied to exactly what was checked. Five passes
without converging stop the loop and put the question to the user as a "checks stuck" wait.

### A report between steps is accepted by Theseus

```mermaid
sequenceDiagram
    participant CC as builder session
    participant Handler as McpHandler
    participant Desk as ReportDesk
    participant Gate as ReportGate
    participant Draw as DiagramCheck
    participant Shell as ShellViewModel
    CC->>Handler: report_back(document, summary)
    Handler->>Desk: Reported(card), on the UI thread
    Desk->>Desk: ChecksPassed(card), each pending link
    Desk->>Gate: Of(link, objective, links, coding step, converged)
    alt Owner, or AfterChecks not converged
        Gate-->>Desk: left for later
    else Theseus
        Desk->>Draw: FaultsIn(report text)
        alt a diagram does not draw
            Desk->>Shell: Notice(not accepted between steps, why)
        else all draw
            Desk->>Shell: AcceptBetweenSteps(link)
            Shell->>Shell: link satisfied, the next card told or started
        end
    end
```

Theseus accepts a report on the user's behalf only between two steps of one objective, only after a coding step's
checks have converged, and never with a diagram that does not draw. When the checks converge later, `ChecksPassed`
runs the same path.

### Accepting a report

```mermaid
sequenceDiagram
    actor User
    participant Window as ReportWindowViewModel
    participant Desk as ReportDesk
    participant Shell as ShellViewModel
    participant Accept as AcceptReport
    participant Ticks as TickDeliveredCriteria
    participant Repo as StoredProjects
    User->>Window: Accept
    Window->>Shell: Confirm(link)
    Shell->>Desk: Confirmed(link)
    Desk->>Desk: accepted by the user, not between steps
    Desk->>Accept: Accepted(project, objective, report, text, day)
    Accept->>Ticks: tick what the Delivers line names
    Ticks->>Ticks: CriteriaAsReported, compare each wording
    Ticks->>Shell: ChangeProject, tick each, the report as evidence
    Accept->>Shell: ChangeProject, count what is still open
    Shell->>Repo: Change(reading, change) each time
    Accept-->>Desk: AcceptedReportOutcome
    alt Done
        Desk->>User: Notice, objective Done, criteria ticked
    else some not ticked
        Desk->>User: Notice, how many still open
    else refused
        Desk->>User: Notice, accepted but not ticked
    end
    opt the Delivers line cannot be read
        Desk->>User: Notice, nothing was ticked
    end
    opt it names a criterion the plan does not have
        Desk->>User: Notice, which one
    end
    opt a criterion reads otherwise than when the report was filed
        Desk->>User: Notice, not ticked, and its number now
    end
```

The report's opening names what it delivered, as `Delivers:` followed by criteria numbers. The user's acceptance of a
report ticks exactly those, each with the report as its evidence. A criterion already ticked keeps its own evidence. A
number the plan does not have is reported, never guessed, and a line that cannot be read is said on the board.

A number can come to mean another criterion when the plan is reshaped. `report_back` therefore keeps how each named
criterion read when the report was filed (`CriteriaNamed`, `LinkReport.Delivered`) and reads them back to the session. On
acceptance `CriteriaAsReported` compares that wording with the plan: its objective's title tells it from a criterion worded the
same elsewhere. A criterion that moved, was reworded, or was added to the document after filing is not ticked. The Report window says so before Accept, and the notice says so after, with the
number the wording has now. A report filed without its wording goes by number, and the notice says that too. The
objective is Done once every criterion is ticked.

### Sending a report back

```mermaid
sequenceDiagram
    actor User
    participant Window as ReportWindowViewModel
    participant Desk as ReportDesk
    participant Shell as ShellViewModel
    participant Sent as SentBackBook
    User->>Window: Send back, with a reason
    Window->>Desk: SendBack(link, reason)
    Desk->>Shell: Reject(link, reason)
    alt the link cannot be rejected
        Shell-->>Desk: why not
    else
        Desk->>Sent: Add(SentBack)
        Desk->>Shell: LogFor(the card it was for, notice)
        Desk->>Shell: Deliver(card, instruction)
    end
    Desk-->>Window: SendBackOutcome
```

The report's author is told what to change, and the card the report was for is told it was sent back, so neither waits
on a report that is not coming.

### A session asks to start a paused card

```mermaid
sequenceDiagram
    actor User
    participant CC as lead session
    participant Handler as McpHandler
    participant Book as StartRequestBook
    participant Shell as ShellViewModel
    CC->>Handler: start_workstream(card, instruction, reason)
    Handler->>Handler: the card is the project's, paused by the user
    Handler->>Book: Ask(card, requester, instruction, reason)
    Handler-->>CC: waits in Waits for you, events will say
    Book-->>Shell: Changed, a StartRequest wait
    alt the user allows
        User->>Shell: AnswerStartRequest(id, allow)
        Shell->>Shell: Resume the card, StartForSession(instruction)
        alt launched
            Shell->>Book: Decide(Allowed)
            Shell->>Shell: TellKey(requester, allowed)
        else not launched
            Shell->>Shell: pause put back, request still waits
        end
    else the user refuses
        User->>Shell: AnswerStartRequest(id, refuse)
        Shell->>Book: Decide(Refused, note)
        Shell->>Shell: TellKey(requester, refused)
    else the card or requester changes first
        Shell->>Book: Decide(Lapsed, why), in the sweeps step
        Shell->>Shell: TellKey(requester, lapsed)
    end
```

Sessions in a project may start each other's cards, but not one the user paused: that becomes a request the user
answers, and the requester learns the answer from its events.

### A criterion nobody works on is told to the lead

```mermaid
sequenceDiagram
    participant Timer as ProjectsModule timer
    participant Work as UnattendedWork
    participant Un as UnattendedCriteria
    participant Log as CardEventLog
    participant Lead as The project's lead
    loop each project whose lead the owner does not hold
        Timer->>Work: Look(), first 10 minutes after start-up, then every 5
        Work->>Un: All(the plan, which cards are at work)
        Un-->>Work: unticked, under way, no Waiting note, no card at work
        alt found at the look before too, and not told since a card last ran on it
            Work->>Log: Append CardEvent ToldUnattended, on the lead's card
            Work->>Lead: one message, by objective and criterion title
        else new, or told already
            Work->>Work: remembered for the next look
        end
    end
```

A card is at work while its session runs, its review or tests run, or its report waits to be accepted. It answers for
the objective its current piece serves, not for one it has moved on from.

### A card is named by two projects

```mermaid
sequenceDiagram
    actor User
    participant Set as ProjectSet
    participant Project
    participant Shell as ShellViewModel
    Set->>Set: CardPlaces, a card in two files
    Set->>Project: Clashes
    Project->>Project: Overview, a KeepInOneProject wait
    User->>Shell: keep it in one project
    Shell->>Shell: KeepInProject(card, keep)
    loop each other project naming it
        Shell->>Shell: EditProject, remove its row
    end
```

A card belongs to one project. When two files both name it, each project shows the clash as a wait, and keeping it in
one removes its row from the others through the normal write path.

### Showing the measures

```mermaid
sequenceDiagram
    actor User
    participant View as ProjectViewModel
    participant Tab as MeasuresViewModel
    participant Pool as Worker thread
    participant Sent as SentBackBook
    User->>View: chooses the Measures tab, or the board refreshes while it is open
    View->>Tab: ReadAsync(pieces, SentBack)
    Tab->>Pool: work out the figures
    Pool->>Sent: History()
    Sent-->>Pool: everything sent back
    Pool-->>Tab: ProjectMeasures and its rows
    alt a later reading has begun
        Tab->>Tab: drop this one
    else
        Tab->>Tab: show it, keeping a list that has not changed
    end
    User->>Tab: Export CSV…
    Tab->>Pool: write the file
    Pool-->>Tab: saved, or why not
```

Nothing is read until the tab is first opened. The open tab is not kept in the settings, so Theseus always opens on
the work.

### Making the overview report

```mermaid
sequenceDiagram
    actor User
    participant Desk as OverviewDesk
    participant Report as OverviewReport
    participant Records as OverviewRecordFiles
    participant Window as ReportWindowViewModel
    participant Pdf as OverviewPdf
    participant Draw as KeptDiagramDrawing
    participant Print as EdgePdfPrinting
    User->>Desk: Overview report, on a project
    Desk->>Report: Make(request), off the UI thread
    Report->>Records: read project.md, notes, specs, reports, plans
    Report->>Report: plan sections, record sections, diagrams collected
    Report->>Records: write overview/OVERVIEW.md
    Report-->>Desk: OverviewMade(path, markdown)
    Desk->>Window: show it, with nothing to accept
    User->>Window: Save as PDF
    Window->>Pdf: SaveAsync(made, title)
    Pdf->>Draw: draw each diagram as a vector
    alt a diagram does not draw
        Draw-->>Pdf: the fault
        Pdf->>Pdf: show its code and why
    end
    Pdf->>Print: PrintAsync(html, OVERVIEW.pdf)
```

The report matches the file, the board and the records at the moment it is made. A project home with no git remote is
marked confidential. Drawn diagrams are kept by `KeptDiagramDrawing`, so a second report with the same diagrams does not
start the browser again.
