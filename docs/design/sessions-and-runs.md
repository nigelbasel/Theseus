[How Theseus works](../how-theseus-works.md) · [Design pages](index.md)

# Sessions and runs

This page shows how Theseus starts a Claude Code session for a card, follows it while it works, stops it, and records
each run. It covers the Sessions, Runs, ClaudeCode and Machine features.

The goal is that a card on the board stands for one piece of work, and Theseus keeps a Claude Code session working it:
started in the right folder with the right opening, followed without asking it anything, stopped cleanly after it has
written its handoff, and recorded so the board knows what ran and how it ended. Two ways of running share one plan: a
session in a Windows Terminal tab the user can watch and type into, and a headless run with no tab, which Theseus
drives and limits by cost, tokens and time.

## Where it sits in the layers

```mermaid
flowchart TD
    subgraph App["Theseus.App"]
        Shell["ShellViewModel partials<br/>Sessions, Stopping, Endings, Headless"]
        LC["LaunchCoordinator, BoardLaunchEventSink,<br/>TabNudge, TranscriptLocator"]
        Mods["SessionsModule, RunsModule, MachineModule"]
    end
    subgraph Model["Theseus.Model"]
        Launching["Launching, Terminal, Messaging"]
        Sessions["Sessions: registry, lifecycles, endings"]
        Stopping["Stopping: requests, routing, closing"]
        Running["Running, Budgets, Breakers"]
        Machine["Usage, Resources, Trust"]
    end
    subgraph Procs["their own processes"]
        Launcher["Theseus.Launcher"]
        Hook["Theseus.Hook"]
    end
    Contracts["Theseus.Contracts<br/>ExchangeFolder, ExchangeFormat"]
    Mods --> LC
    Mods --> Shell
    Shell --> LC
    Shell --> Sessions
    Shell --> Stopping
    Shell --> Running
    LC --> Launching
    LC --> Running
    Launcher --> Launching
    Hook --> Stopping
    Launching --> Contracts
    Hook --> Contracts
```

The decisions are in the model: which start mode, which folder, what the opening says, which route a stop takes, when
a session may be closed, whether a run may start and when its breaker trips. The App holds the sequences that join
them to the desktop (`LaunchCoordinator`, the shell's partials) and the modules that wire them. The launcher and the
hook are separate programs that reference only Model and Contracts.

## Scenarios

| Scenario | What it shows |
|---|---|
| [Starting a card in a tab](#starting-a-card-in-a-tab) | from Start to a running session, end to end |
| [A start is refused before it launches](#a-start-is-refused-before-it-launches) | missing tools, a closed project, a paused card, inputs not ready, a start in flight |
| [The terminal will not start](#the-terminal-will-not-start) | the alias fallback, and a card left as a ghost |
| [The tab never redeems its ticket](#the-tab-never-redeems-its-ticket) | a ticket that lapses, is unknown, or has expired |
| [A resume dies at once](#a-resume-dies-at-once) | the launcher starts a fresh session instead |
| [A session ends in its tab](#a-session-ends-in-its-tab) | the user exits, or Claude Code crashes |
| [A session disappears unreported](#a-session-disappears-unreported) | a closed window or a shutdown, settled by the run log |
| [Adopting a session the board lost](#adopting-a-session-the-board-lost) | a running session no card follows |
| [Stopping a session in a tab](#stopping-a-session-in-a-tab) | the hook hands over the stop, Theseus types `/exit` |
| [Stopping an idle session or one with no hook](#stopping-an-idle-session-or-one-with-no-hook) | waking it, and the paste-it-yourself route |
| [The exit cannot be typed](#the-exit-cannot-be-typed) | console refused, tab nudged, Close now offered |
| [A stop meant for an earlier run](#a-stop-meant-for-an-earlier-run) | the request is retired, not acted on |
| [A card ends itself after its report](#a-card-ends-itself-after-its-report) | a finished card asked to hand over and close |
| [Carrying on after a network error](#carrying-on-after-a-network-error) | an unattended card told to go on, with back-off |
| [Handing work to a running session](#handing-work-to-a-running-session) | a tell queued and the session woken |
| [A headless run](#a-headless-run) | start, stream, record |
| [A headless run cut short when Theseus closes](#a-headless-run-cut-short-when-theseus-closes) | recorded at the next start |
| [A headless run waits in the queue](#a-headless-run-waits-in-the-queue) | all slots taken |
| [A headless run is refused](#a-headless-run-is-refused) | budget spent or breaker tripped |
| [A headless run reaches its cost limit](#a-headless-run-reaches-its-cost-limit) | asked to stop, then a hand-off run |
| [A headless run overruns or never begins](#a-headless-run-overruns-or-never-begins) | interrupted over time, ended when no session begins |
| [A breaker trips and is reset](#a-breaker-trips-and-is-reset) | the card paused, then reset and started |
| [Opening a headless run in a tab](#opening-a-headless-run-in-a-tab) | the user takes over |
| [Reading the account and the machine](#reading-the-account-and-the-machine) | usage polled with back-off, resources sampled |

## Code folders

None of these four features has a single folder:

| Feature | Where the code is |
|---|---|
| Sessions | `src/Theseus.Model/Sessions`, `src/Theseus.Model/Launching`, `src/Theseus.Model/Stopping`, `src/Theseus.Model/Messaging` (the launch pipe), `src/Theseus.Model/Terminal`, `src/Theseus.Model/Status`; `SessionLifecycle`, `CardState` and `SessionRun` in `src/Theseus.Model/Domain`; `src/Theseus.App/Services` (`LaunchCoordinator`, `BoardLaunchEventSink`, `TabNudge`, `TerminalWindows`); `src/Theseus.App/ViewModels` (`ShellViewModel.Sessions.cs`, `ShellViewModel.Stopping.cs`, `ShellViewModel.Endings.cs`, `SessionsViewModel`, `LiveSessionViewModel`); `src/Theseus.App/Composition/SessionsModule.cs` |
| Runs | `src/Theseus.Model/Running` (headless runs and their ledger), `src/Theseus.Model/Budgets`, `src/Theseus.Model/Breakers`; `RunEnd`, `BreakerTrip` in `src/Theseus.Model/Domain`; `RunLog` in `src/Theseus.Model/Persistence`; `src/Theseus.Model/Runs` holds `RunId`; `ShellViewModel.Headless.cs`, `ShellViewModel.Runs.cs`; `src/Theseus.App/Composition/RunsModule.cs` |
| ClaudeCode | the readers of Claude Code's files in `src/Theseus.Model/Sessions`, `src/Theseus.Model/Usage` and `src/Theseus.Model/Trust`; the transcript readers in `src/Theseus.App/Services` (`TranscriptLocator`, `TranscriptFacts`, `TranscriptTail`), and a second `TranscriptTail` in `src/Theseus.Model/Questions` for the hook |
| Machine | `src/Theseus.Model/Resources` (processor and memory), `src/Theseus.Model/Usage` (the account's usage limits), `src/Theseus.App/Composition/MachineModule.cs` |
| The other processes | `src/Theseus.Launcher`, `src/Theseus.Hook`, `src/Theseus.Contracts` |

## The processes and the files between them

```mermaid
flowchart LR
    subgraph App["Theseus app"]
        LC[LaunchCoordinator]
        Pipe[LaunchPipeServer]
        Sink[BoardLaunchEventSink]
        Shell[ShellViewModel]
        HR[HeadlessRunner]
    end
    WT[Windows Terminal tab]
    L[Theseus.Launcher]
    CC[Claude Code session]
    H[Theseus.Hook]
    subgraph Files["Files on disk"]
        Reg["sessions registry"]
        Trans["transcripts"]
        Stops["stop requests and tells"]
        Status[status file]
        Inbox[question inbox]
        Runs[runs.jsonl]
        Ledger[run ledger]
    end
    LC -->|starts wt.exe| WT
    WT --> L
    L <-->|named pipe| Pipe
    Pipe --> Sink
    L -->|starts| CC
    CC -->|runs on each event| H
    CC --> Reg
    CC --> Trans
    Shell -->|writes| Stops
    H -->|claims| Stops
    H -->|reads| Status
    H -->|writes facts| Inbox
    Shell -->|reads| Reg
    Sink -->|appends| Runs
    HR -->|starts headless| CC
    HR --> Ledger
```

A session in a tab involves four processes. The app starts Windows Terminal. The terminal runs the launcher in a new
tab. The launcher starts Claude Code. Claude Code runs the hook on its own events. The app and the launcher talk over a
named pipe; everything else passes through files. A headless run has no terminal and no launcher: the app starts
Claude Code itself and reads its output stream.

## The object model

### Planning a launch

```mermaid
classDiagram
    class LaunchCoordinator {
        +Launch(workstream, planPath, startMode, reason, chosenOnTheCard) string
        +bool CanLaunch
        +string Impediment
        +LaunchesInFlight InFlight
        +HeadlessRunner Headless
        +string LastRefusal
        +StartBlock LastBlock
        +ObjectiveRunModes RunModes
        +RunModeOf(workstream) RunMode
    }
    class ObjectiveRunModes {
        +For(workstream) RunMode
        +RunsHeadless(project, objective) bool
        +Toggle(project, objective) bool
    }
    class RunModeChoice {
        +For(workstream, projectModes, objectiveRunsHeadless) RunMode
    }
    class StartModeChoice {
        +For(requested, hasTranscript, role, chosenOnTheCard) LaunchMode
    }
    class StartFolders {
        +Arrange(workstream, worktreesFolder, ...) StartArrangement
    }
    class SessionOpening {
        +For(...) string
        +ForResume(...) string
    }
    class WindowGroupName {
        +For(...) string
    }
    class WorkstreamLaunchPlanner {
        +Plan(request, expiresUtc) WorkstreamLaunchPlan
    }
    class WorkstreamLaunchPlan {
        LaunchTicket Ticket
        TerminalExecutablePath
        TerminalArguments
    }
    class LaunchTicket {
        Ticket
        WorkstreamKey
        ExpiresUtc
        LaunchSpec Spec
    }
    class LaunchSpec {
        SessionId
        Mode
        WorkingDirectory
        Prompt
        PromptIfReminted
        Headless
        MaxBudgetUsd
        PluginDirectory
    }
    class ITerminalResolver {
        <<interface>>
        +Resolve() TerminalResolution
    }
    class IRunLog {
        <<interface>>
        +Append(SessionRun)
        +AppendEnd(RunEnd list)
        +Read() runs
    }
    LaunchCoordinator ..> StartModeChoice
    LaunchCoordinator ..> StartFolders
    LaunchCoordinator ..> SessionOpening
    LaunchCoordinator ..> WindowGroupName
    LaunchCoordinator ..> WorkstreamLaunchPlanner
    LaunchCoordinator --> ITerminalResolver
    LaunchCoordinator --> IRunLog
    LaunchCoordinator --> ObjectiveRunModes
    ObjectiveRunModes ..> RunModeChoice
    WorkstreamLaunchPlanner --> WorkstreamLaunchPlan
    WorkstreamLaunchPlan --> LaunchTicket
    LaunchTicket --> LaunchSpec
```

`LaunchCoordinator`, in `App/Services`, joins the model's decisions to the desktop. It decides whether to resume the
last conversation or start fresh (`StartModeChoice`), which folder to start in so Claude Code does not ask to trust each
worktree (`StartFolders`), leaving out a folder the card lists that no longer exists, which Claude Code would refuse, from the folders it adds and
the repositories the opening lists, and saying so on the card once the start has gone through (`FoldersLeftOut`), what the opening prompt says (`SessionOpening`), and which terminal window the tab joins
(`WindowGroupName`: same name, same window). The model's `WorkstreamLaunchPlanner` turns that into a ticket that holds
the full `LaunchSpec`, and into the `wt.exe` arguments that open a tab running the launcher with only the pipe name and
the ticket. The specification never goes on a command line. It carries the folder of the plugin Theseus is installed with, unless the
team has its own ([The Method screen](method.md#m10-a-session-starts-with-the-plugin-theseus-carries)), and
`THESEUS_LEAD` in the environment of a session on a project's lead card, which `ProjectLeads` tells from the project's
plan. When the card's run mode is headless, the coordinator plans
the same specification and hands it to the `HeadlessRunner` instead. The mode is `ObjectiveRunModes.For`: the card's
own, else headless when its objective is one the owner switched to headless (kept in the settings by project and
objective title), else its project's, else its role's (`RunModeChoice`).

### The launch pipe and the launcher

```mermaid
classDiagram
    class LaunchPipeServer {
        +Register(ticket)
        +Withdraw(ticket)
        +Start()
        +SweepLapsed() int
    }
    class ILaunchEventSink {
        <<interface>>
        ShimConnected(ticket, pid)
        TicketRefused(ticket, reason)
        TicketLapsed(ticket, workstreamKey)
        Started(ticket, payload)
        Reminted(ticket, payload)
        Exited(ticket, payload)
        Disconnected(ticket)
    }
    class BoardLaunchEventSink {
        +Expect(ticket, workstreamKey, runId)
        +Action StartLost
    }
    class HeadlessStarts {
        +Refused(card, why)
        +Ended(run)
    }
    class LostStart {
        +Say(card, why, isCertain, now)
    }
    class CarriedAnswers {
        +Launched(start, session)
        +Refused(start)
        +Lost(card, isCertain)
        +Take(card)
        +StartedOtherwise(card, session)
        +Replaced(card, previous, next)
        +NeverBegan(card)
        +Ended(run)
        +Recheck(card, liveSince)
    }
    class CarriedAnswerStore {
        +Keep(card, CarriedAnswer)
        +Forget(card)
        +IsInherited(card) bool
    }
    class StartRefusals {
        +AskedBy(workstream, session's card)
        +Refused(workstream, why)
        +TellWhoAsked(card, why)
    }
    class ShimProtocol {
        Serialise(kind, payload)
        PayloadAs(envelope)
    }
    class ShimMessageKind {
        <<enumeration>>
        Hello
        LaunchSpec
        Error
        Started
        Reminted
        Exited
    }
    class LauncherPipeClient {
        Connect(pipe, timeout)
        Redeem(ticket, pid) LaunchSpec
    }
    class ILaunchReporter {
        <<interface>>
        Started(sessionId, pid)
        Reminted(previous, next, reason)
        Exited(sessionId, exitCode, durationMs)
    }
    class ClaudeProcessRunner {
        RemintWindow 5 s
        Run(spec, reporter) ClaudeRunResult
    }
    LaunchPipeServer --> ILaunchEventSink
    ILaunchEventSink <|.. BoardLaunchEventSink
    BoardLaunchEventSink ..> LostStart : through the shell's StartLost
    HeadlessStarts ..> LostStart : through the shell's StartLost
    LostStart --> StartRefusals
    LostStart ..> CarriedAnswers : what the start took waits again
    CarriedAnswers --> CarriedAnswerStore
    LaunchPipeServer ..> ShimProtocol
    LauncherPipeClient ..> ShimProtocol
    ShimProtocol --> ShimMessageKind
    ILaunchReporter <|.. LauncherPipeClient
    ClaudeProcessRunner --> ILaunchReporter
```

The pipe server lives in the app and the client in the launcher, and both use `ShimProtocol` from `Model/Messaging`, so
the messages are defined once. The server keeps each registered ticket until it is redeemed or lapses; a sweep every
fifteen seconds lapses the ones nobody redeemed. `BoardLaunchEventSink` turns each event into a card state on the UI
thread and writes the run's ending to the run log. In the launcher, `ClaudeProcessRunner` starts Claude Code, waits for
it, and reports through `ILaunchReporter`, which the pipe client implements.

### Following live sessions

```mermaid
classDiagram
    class IClaudeSessionRegistry {
        <<interface>>
        +Read() SessionRegistrySnapshot
    }
    class SessionRegistryReader
    class SessionRegistryWatcher {
        +event Changed
    }
    class SessionRegistrySnapshot {
        Live
        +WithSessionId(id) sessions
    }
    class LiveSession {
        Pid
        SessionId
        Cwd
        Status
        StartedUtc
        StatusSinceUtc
    }
    class IProcessProbe {
        <<interface>>
    }
    class SessionsViewModel {
        +Snapshot
        +Refresh()
        +Find(sessionId) LiveSessionViewModel
    }
    class RunEndings {
        +Reconcile(runs, live, now) runs
    }
    class LostSessions {
        +Find(workstreams, live) lost
    }
    class CardRuns {
        +Of(runs) CardRuns
        +For(cardKey) runs
    }
    class CardLifecycle {
        +For(key, status, live, runs, now, hasOpenQuestion) CardState
    }
    class SessionActivity {
        +For(status) SessionLifecycle
    }
    IClaudeSessionRegistry <|.. SessionRegistryReader
    SessionRegistryReader --> IProcessProbe
    SessionRegistryWatcher --> IClaudeSessionRegistry
    SessionRegistrySnapshot o-- LiveSession
    SessionsViewModel --> IClaudeSessionRegistry
    RunEndings ..> LiveSession
    LostSessions ..> LiveSession
    CardLifecycle ..> SessionActivity
    CardRuns ..> CardLifecycle : a card's own runs
```

Theseus does not ask a session what it is doing; it reads the files Claude Code keeps. The registry has one entry per
live session, and `SessionRegistryReader` counts an entry only if its process is running. A watcher on that folder asks
the shell to refresh. On each refresh the lifecycles step settles the run log with `RunEndings` and groups it by card
with `CardRuns`, and reads each session's question, prompt and stop request and how each idle session's turn ended, with `SessionFiles`, off the window's thread;
back on it, it asks `CardLifecycle` for each card's state from that card's
own runs, using `SessionActivity` to map the registry's `busy`, `idle` and `waiting`. No card's state scans every run.
`LostSessions` finds live sessions that belong to a card but are not followed by it.

### Other readers of Claude Code's files

```mermaid
classDiagram
    class SessionTodoReader {
        reads the task lists
    }
    class WorkflowRunReader {
        reads a session's workflow runs
    }
    class WorkflowActivityReader
    class SubagentActivityReader {
        reads running subagents
    }
    class TranscriptLocator {
        +Find(sessionId) path
        +ProjectsRoot
    }
    class TranscriptTail {
        +Read(path) last entries
    }
    class TransportError {
        +EndedOn(tail) time
    }
    class ClaudeAccountReader {
        reads the account
    }
    class ClaudeFolderTrust {
        patches folder trust
    }
    class ShellViewModel
    ShellViewModel --> SessionTodoReader : what each card is doing
    ShellViewModel --> WorkflowRunReader
    ShellViewModel --> WorkflowActivityReader
    ShellViewModel ..> TranscriptLocator : resume, transcripts
    ShellViewModel ..> TransportError
    TransportError ..> TranscriptTail
    ShellViewModel ..> ClaudeAccountReader
    ShellViewModel ..> ClaudeFolderTrust : trust before a launch
```

These read the rest of what Claude Code writes: a session's task list (the "doing" line on a card), its workflow runs
and subagents, its transcript (whether a resume is possible, and whether the last turn ended on a network error), the
signed-in account, and the folder trust Claude Code asks about. Only `ClaudeFolderTrust` writes, and only the named
trust keys, so a launched session is not stopped at a trust question. Add, Reset and Undo in Options rewrite the file
in the background, one press at a time, and take turns with the launches that write it.

### Stop requests

```mermaid
classDiagram
    class PendingStopRequest {
        SessionId
        WorkstreamKey
        Title
        Text
        AskedUtc
        ExpiresUtc
        HandoffPath
        DeliveredUtc
    }
    class StopRequestStore {
        +Write(request, sessionStartedUtc)
        +Waiting(sessionId) PendingStopRequest
        +Claim(sessionId, deliveredUtc) PendingStopRequest
        +Delivered(sessionId) PendingStopRequest
        +Cancel(sessionId) bool
        +Retire(sessionId) bool
        +Sweep(now, finished) int
    }
    class StopRouting {
        +For(lifecycle, hookInstalled, alreadyAsked, alreadyDelivered) StopRoute
    }
    class StopRoute {
        <<enumeration>>
        WaitForTurnEnd
        Nudge
        AnswerItFirst
        Interrupt
        PasteYourself
        AlreadyDelivered
    }
    class HookTurn {
        +Deliver(input, stops, tells, now) PendingStopRequest
    }
    class StopHookDelivery {
        +For(eventName, text) StopHookDelivery
        ExitCode
    }
    class SessionTells {
        +Tell(...) bool
        +Queue(...) bool
        +TakeForStart(sessionId, now) string
    }
    StopRequestStore o-- PendingStopRequest
    StopRouting --> StopRoute
    HookTurn --> StopRequestStore : stops, then tells
    HookTurn ..> StopHookDelivery
    SessionTells --> StopRequestStore : the tells folder
```

A stop is a file addressed to one session, in a folder both the app and the hook can reach. The app writes it; the hook
claims it by moving it, so it is delivered once. A tell (more work, or a decision the user made on the board) uses the
same store in its own folder, through `SessionTells`. `StopRouting` picks how to deliver: wait for the turn to end,
wake an idle session, ask the user to answer its open question first, interrupt, or, with no hook installed, ask the
user to paste the text. `StopHookDelivery` turns a claimed request into what the hook prints and its exit code.

### Closing after the handoff

```mermaid
classDiagram
    class SessionClosing {
        Quiet 20 s
        ExitCommand
        +Decide(delivered, startedUtc, handoffWritten, status, statusSince, now, alreadyTyped) CloseDecision
        +HandedBefore(request, startedUtc) bool
        +IsSpent(request, status, now) bool
    }
    class CloseDecision {
        CloseVerdict Verdict
        QuietEndsUtc
    }
    class CloseVerdict {
        <<enumeration>>
        Skip
        Wait
        Close
        Retire
    }
    class StopState {
        StopStage Stage
        AtUtc
        Failure
        +Of(...) StopState
    }
    class StopStage {
        <<enumeration>>
        Asked
        HandedOver
        HandoffWritten
        ExitTyped
        ExitFailed
    }
    class ConsoleTyping {
        +TypeLine(pid, line) ConsoleTypingOutcome
    }
    class TabNudge {
        +Nudge(pid, name, line) NudgeOutcome
    }
    class StopTiming {
        +HandoffWrittenUtc(path)
        +ReportFinished(...)
        +ReportUnfinished(...)
    }
    SessionClosing ..> CloseDecision
    CloseDecision --> CloseVerdict
    StopState --> StopStage
    TabNudge ..> ConsoleTyping : tried when typing reached nothing
```

`SessionClosing.Decide` closes only a session that is idle, has been quiet for twenty seconds, and has written a
handoff newer than its stop request. It retires a request that was handed to an earlier run of the same session.
`ConsoleTyping` types into the session's console directly; `TabNudge` is the fallback through the terminal window.
`StopState.Of` works out the stage from what is on disk and what the app tried, so nothing stores the stage itself.

### Headless runs

```mermaid
classDiagram
    class HeadlessRunner {
        +Submit(HeadlessSubmission) queuePosition
        +Block(workstream) StartBlock
        +Refusal(workstream) string
        +Holds(workstream) bool
        +StateOf(workstream) HeadlessCardState
        +AskToStop(workstream) bool
        +InterruptAsync(workstream)
        +ToolCalled(sessionId, tool)
        +Tick()
        +RecordRunsCutShort()
        +Action Tripped
        +Action Ended
    }
    class RunsCutShort {
        +Began(HeadlessRun, processId)
        +RecordEach(recorded)
        +ProcessStillGoingFor(workstream) processId
    }
    class RunUnderWay {
        HeadlessRunStart Start
        StartedUtc
        ProcessId
        ProcessStart
    }
    class HeadlessQueue {
        +Cap
        +Enter(workstream) position
        +TakeNext() workstream
        +Leave(workstream)
    }
    class HeadlessSubmission {
        Workstream
        Spec
        Reason
        StopText
    }
    class HeadlessRun {
        +Begin(prompt)
        +Observe(line)
        +Tick(now) HeadlessRunAction
        +AskToStop() bool
        +Interrupt(outcome, now)
        +Ended(exitCode, now, madeProgress) RunRecord
        +CutShort(lastHeard) RunRecord
        +bool HitCostCap
    }
    class HeadlessRunStart {
        RunId
        Reason
        RunLimits Limits
        IsHandoffRun
        OverTimeGrace
    }
    class IHeadlessProcess {
        <<interface>>
    }
    class HeadlessProcess
    class RunStreamParser {
        +Parse(line) RunStreamEvent
    }
    class IRunLedger {
        <<interface>>
        +Append(RunRecord)
        +Read() records
    }
    class RunLedger
    HeadlessRunner --> HeadlessQueue
    HeadlessRunner --> IRunLedger
    HeadlessRunner --> RunsCutShort
    RunsCutShort --> IRunLedger
    RunsCutShort o-- RunUnderWay : begun.jsonl
    RunsCutShort ..> HeadlessRun : replays its output
    HeadlessRunner ..> HeadlessSubmission
    HeadlessRunner o-- HeadlessRun : one per active card
    HeadlessRun --> HeadlessRunStart
    HeadlessRun ..> RunStreamParser
    HeadlessRunner ..> IHeadlessProcess
    IHeadlessProcess <|.. HeadlessProcess
    IRunLedger <|.. RunLedger
```

`HeadlessRunner` owns every headless run. It queues a card when all slots are taken, starts Claude Code with streamed
JSON on standard input and output, and keeps one `HeadlessRun` per card. The run reads each output line for tokens,
cost and the last thing said, and its `Tick`, every two seconds from a dispatcher timer, checks its limits. A run is
written to the stream, not typed into, so a headless stop is a message on its input.
Lines for a run's input are queued and written in the background, never by the thread that holds the run: a child slow
to read its input would otherwise hold the run with it, and with it the tick on the window's thread and the reading of
the child's own output, which the child waits on before it reads again. The tick skips a run that is busy and checks it
on the next.

### Two records of a run

```mermaid
classDiagram
    class SessionRun {
        Id
        ClaudeSessionId
        WorkstreamKey
        LaunchMode
        StartedUtc
        EndedUtc
        ExitReason
        WindowName
    }
    class RunEnd {
        RunId
        EndedUtc
        ExitCode
        SessionExitReason Reason
    }
    class RunLog {
        runs.jsonl
    }
    class RunRecord {
        RunId
        Workstream
        RunReason Reason
        RunOutcome Outcome
        CostUsd
        Tokens
        Limit
        MadeProgress
        IsHandoffRun
    }
    class RunOutcome {
        <<enumeration>>
        Completed
        StoppedAtLimit
        Crashed
        FailedStart
        Failed
        OverTime
        Interrupted
        CutShort
    }
    class RunReason {
        <<enumeration>>
        Owner
        Duty
        Queue
        Verifier
    }
    class RunLedger
    RunLog o-- SessionRun
    RunLog o-- RunEnd : appended later, joined by run id
    RunLedger o-- RunRecord
    RunRecord --> RunOutcome
    RunRecord --> RunReason
```

Every session, in a tab or headless, gets a `SessionRun` line in `runs.jsonl` when it starts and a `RunEnd` line when
it ends; the log is append-only, and a run's ending is joined to it by its id. Headless runs also get a `RunRecord` in
the run ledger, with outcome, cost, tokens and whether the run made progress. The run log answers "what ran and when"
for every card; the ledger answers "what did it cost and did it work" for budgets and breakers.

### Budgets and breakers

```mermaid
classDiagram
    class BudgetSettings {
        run cost, tokens, time
        card day cost
        project day cost
        stop share
        HandoffAllowanceUsd
    }
    class DayBudget {
        +Check(budgets, ledger, card, project, now, zone) BudgetVerdict
    }
    class BudgetVerdict {
        RunLimits Limits
        BudgetLimit Reached
    }
    class RunLimits {
        CostUsd
        Tokens
        Time
    }
    class BreakerSettings {
        crashes in a row
        runs with no progress
        same error in a row
        OverTimeGraceMinutes
    }
    class BreakerJudge {
        +After(runs, settings, now) BreakerTrip
    }
    class BreakerTrip {
        Said
        AtUtc
    }
    DayBudget ..> BudgetSettings
    DayBudget --> BudgetVerdict
    BudgetVerdict --> RunLimits
    BreakerJudge ..> BreakerSettings
    BreakerJudge --> BreakerTrip
```

Budgets come from `BudgetSettings`, per project or overall. Before a run, `DayBudget.Check` adds up the day's ledger
and returns the limits the run may use, or what is spent. After each run, `BreakerJudge` looks at the card's runs since
its breaker was last reset: three crashes or failed starts in a row, three runs in a row with no progress, three ending
on the same error, or a single run over time trips it; the counts are settings. A trip is stored on the card as a
`BreakerTrip`, which pauses it until the user resets it.

### The machine

```mermaid
classDiagram
    class MachineModule
    class UsageViewModel
    class IUsageClient {
        <<interface>>
    }
    class OAuthUsageClient
    class ICredentialSource {
        <<interface>>
    }
    class CredentialFileSource
    class UsagePollSchedule {
        MinimumInterval 180 s
        +RecordSuccess()
        +RecordThrottled()
        +RecordFailure()
    }
    class ResourcesViewModel
    class ResourceSampler {
        +Take(table, sessionRoots) ResourceReading
    }
    class ICoreCounters {
        <<interface>>
    }
    class PdhCoreCounters
    class ResourceReading
    class SessionResources
    class CoreClampWatch {
        +Observe(sample) CoreClampState
    }
    MachineModule ..> UsageViewModel
    MachineModule ..> ResourcesViewModel
    UsageViewModel --> IUsageClient
    UsageViewModel --> UsagePollSchedule
    IUsageClient <|.. OAuthUsageClient
    OAuthUsageClient --> ICredentialSource
    ICredentialSource <|.. CredentialFileSource
    ResourcesViewModel --> ResourceSampler
    ResourcesViewModel --> ICoreCounters
    ICoreCounters <|.. PdhCoreCounters
    ResourceSampler ..> ResourceReading
    ResourceReading o-- SessionResources
    ResourcesViewModel --> CoreClampWatch
```

The machine feature tells the user how much of the account's usage is left and how hard the computer is working. The
usage client reads Claude Code's stored sign-in and asks the account's usage endpoint on a schedule that backs off when
it is throttled. The resources view model reads the processor through Windows' performance counters, and the sampler
takes the process table and works out each live session's share. `CoreClampWatch` warns when the machine keeps most of
its processors parked while the rest are saturated.

### The machine's load and pressure

```mermaid
classDiagram
    class ResourcesViewModel {
        +string PressureText
        +bool UnderPressure
    }
    class SystemMemory {
        +Read() MemoryStatus
    }
    class PdhDiskCounters {
        +Read() DiskLoad
    }
    class ProcessGroups
    class LoadSample {
        <<record>>
        +Line() string
    }
    class PressureWatch {
        +RefreshGap$
        +bool UnderPressure
        +Observe(sample) PressureState
    }
    class PressureState {
        <<record>>
        +bool Started
        +bool Ended
        +string Heaviest
    }
    class LoadLog {
        +Write(line)
    }
    class CallTimes {
        +Record(name, took)
        +Summary() string
    }
    class Reconciliation {
        +Gap
    }
    ResourcesViewModel --> SystemMemory
    ResourcesViewModel --> PdhDiskCounters
    ResourcesViewModel --> ProcessGroups
    ResourcesViewModel ..> LoadSample
    ResourcesViewModel --> PressureWatch
    PressureWatch ..> PressureState
    ResourcesViewModel --> LoadLog
    ResourcesViewModel --> CallTimes
    MachineModule ..> Reconciliation : Gap from UnderPressure
```

Each resources sample, off the window's thread, reads memory (`SystemMemory`), the disks (`PdhDiskCounters`) and the
processors, groups the process table into the kinds of work that load the machine (`ProcessGroups`: sessions, builds and
tests, Docker, Defender), and makes a `LoadSample`. The sample's line goes to the load log, `load-YYYYMMDD.log` beside
the main log in the main log's line shape, with the last 14 days kept; so does the `CallTimes` summary of the tool and
lock calls since the last sample (how many of each, and the slowest), so a recorded day shows every budget without a
line per call. `PressureWatch` decides from the samples whether the machine is under pressure: three strained samples in
a row begin it and six clear ones end it, so a spike does not. While it holds, `PressureText` is the status bar's
warning, naming what is scarce and what holds the most, its start and end are logged once each, and `MachineModule`
gives `Reconciliation.Gap` the `PressureWatch.RefreshGap`, so background refreshes are spaced at least ten seconds
apart. A command's own refresh does not wait out the gap.

```mermaid
sequenceDiagram
    participant Res as ResourcesViewModel
    participant Pool as thread pool
    participant Watch as PressureWatch
    participant Log as LoadLog
    participant Rec as Reconciliation
    loop the resources timer
        Res->>Pool: sample
        Pool->>Pool: SystemMemory, PdhDiskCounters, ProcessGroups to LoadSample
        Pool->>Log: Write(sample.Line()), Write(CallTimes.Summary())
        Pool-->>Res: sample
        Res->>Watch: Observe(sample)
        alt pressure began or holds
            Res->>Res: PressureText = "The machine is under pressure: ..."
        else it ended
            Res->>Res: PressureText = ""
        end
    end
    Rec->>Res: UnderPressure?
    alt under pressure
        Rec->>Rec: next background pass no sooner than RefreshGap
    end
```

## States

### A session's life on its card

```mermaid
stateDiagram-v2
    [*] --> NotStarted
    NotStarted --> Launching: the launcher connects
    Launching --> Running: Claude Code started
    Launching --> Ghost: ticket refused or lapsed
    Running --> Idle: registry says idle
    Idle --> Running: registry says busy
    Running --> NeedsAttention: registry says waiting
    Idle --> NeedsAttention: an open question to the user
    NeedsAttention --> Running: the user answers
    Running --> Ended: exited with code 0
    Idle --> Ended: exited with code 0
    Running --> Ghost: exited with an error
    Idle --> Ghost: exited with an error
    Ended --> NotStarted: next day
    Ghost --> Launching: Start again
    Ended --> Launching: Start again
```

`SessionLifecycle` holds the states a card can show. While a session is live, `SessionActivity` maps its registry
status. Once it has gone, `CardLifecycle` reads the run log: a run during today makes the card Ended, an older one makes
it not started today, with when it last ran. Launching and Ghost are set only by `BoardLaunchEventSink`, from what the
launcher reports. A tab waiting at Claude Code's folder-trust question shows NeedsAttention, from `TrustPrompt`, before
the session has registered.

### What Start and Stop read

```mermaid
stateDiagram-v2
    [*] --> Stopped
    Stopped --> Starting: Start, launch in flight
    Starting --> Running: the session registers
    Starting --> FailedToStart: the launch is refused, lost or exits with an error
    FailedToStart --> Starting: Start again
    Running --> Stopping: Stop, or its project's stop
    Stopping --> Stopped: the session's process has gone
    Running --> Stopped: the session ends by itself (finishes, exits or crashes)
```

`CardRunState` folds the card's lifecycle, whether a launch is in flight, when a stop was asked and why a start failed
into one state. A board card holds these in its `CardRunFace`, which builds the state once per change at the time the
shell's refresh last gave, so a stop that overruns is said on the next refresh. Every place that offers Start or Stop for a card reads it: the card's buttons and words, its drawer,
Start and Stop on the selection, and the boxes of the project view and All projects (`PieceCard.CanStart`,
`PieceCard.CanStop`). Only Stopped and Failed to start offer Start; only Running offers Stop. Stopping lasts until the
process has gone, and past ten minutes names the card it waits on. A project's `ProjectStanding` does the same for the
project card, its tab, its page and its All projects row: Starting, Running, Stopping (with how many sessions are still
to end) and Stopped since a date, with Let it run.

While a card or its project is held (paused, blocked, archived, stopped by the user, or its project stopped or
stopping), what it waits on the user for leaves Waits for you, Needs you, the counts and Active only, and comes back
when it runs. Opening a card from any of them lifts whatever hides it (`BoardViewModel.Uncover`): Active only, the
search's Hide the rest, Show, a folded row or column, and the folded project card that keeps it. The notice line says
what was lifted, as "Active only, the folded Build column hid <card>, so they were lifted."

A question its session asked with ask_owner is the exception: it stays in Waiting for you's Questions, with a button per
answer, because the session refuses instructions until it is answered; a held card's answer is kept until it next runs.

### A launch ticket

```mermaid
stateDiagram-v2
    [*] --> Registered: Register(ticket), InFlight.Began
    Registered --> Withdrawn: the terminal would not start
    Registered --> Lapsed: two minutes, no Hello
    Registered --> Redeemed: Hello with this ticket
    Redeemed --> Refused: expired when presented
    Redeemed --> Connected: ShimConnected, spec sent
    Connected --> Started: Started
    Started --> Started: Reminted
    Started --> Exited: Exited
    Connected --> Disconnected: pipe broke
    Started --> Disconnected: pipe broke
    Withdrawn --> [*]
    Lapsed --> [*]
    Refused --> [*]
    Exited --> [*]
    Disconnected --> [*]
```

A ticket is single use: the server removes it when it is redeemed and remembers who redeemed it, so a second launcher
presenting the same ticket is refused and the log says which launcher had it first. Lapsed and refused tickets leave the
card a ghost; a disconnect writes an ending of crashed or killed.

### A stop request for a tab session

```mermaid
stateDiagram-v2
    [*] --> Asked: request written
    Asked --> HandedOver: the hook claimed it
    HandedOver --> HandoffWritten: handoff file newer than the request
    HandoffWritten --> ExitTyped: /exit typed
    HandoffWritten --> ExitFailed: typing refused or focus lost
    ExitFailed --> ExitTyped: tried again, or Close now
    ExitTyped --> [*]: request retired
    Asked --> [*]: cancelled by a new start, or expired
    HandedOver --> [*]: retired, a newer run of the session started
```

A request lives four hours at most; the sweeps step of each refresh removes expired ones. Starting the card again
cancels a request not yet delivered.

### One card's headless run

```mermaid
stateDiagram-v2
    [*] --> Queued: no free slot
    [*] --> Starting: a free slot
    Queued --> Starting: a slot frees
    Starting --> Refused: budget spent, cannot prepare, or the run cut short is still going
    Starting --> Running: process started, prompt written
    Starting --> Ended: process would not start
    Running --> StopAsked: past the stop share, or the user stops it
    Running --> Interrupting: past its time and the grace
    Running --> Ending: no session within the start allowance
    StopAsked --> Ended: exits
    Interrupting --> Ended: exits, or ended
    Ending --> Ended
    Running --> Ended: exits by itself
    Running --> CutShort: Theseus closes
    CutShort --> [*]: recorded at the next start, its process ended
    Ended --> HandoffRun: stopped at its cost cap
    HandoffRun --> Judged: exits
    Ended --> Judged
    Judged --> Tripped: BreakerJudge trips
    Judged --> [*]: next queued card starts
    Tripped --> [*]
    Refused --> [*]
```

`HeadlessRunner` drives these states; `HeadlessRun` holds the limits and decides when to ask, interrupt or end. A run
the user takes over into a tab is not judged, so taking over never trips a breaker.

## The scenarios step by step

### Starting a card in a tab

```mermaid
sequenceDiagram
    actor User
    participant Shell as ShellViewModel
    participant LC as LaunchCoordinator
    participant Pipe as LaunchPipeServer
    participant WT as Windows Terminal
    participant L as Theseus.Launcher
    participant CC as Claude Code
    participant Sink as BoardLaunchEventSink
    participant Log as RunLog
    User->>Shell: Start on a card
    Shell->>Shell: StartMany, checks, worktrees, waiting tell
    Shell->>LC: Launch(workstream, planPath, startMode)
    LC->>LC: StartModeChoice, StartFolders, SessionOpening, WindowGroupName
    LC->>LC: WorkstreamLaunchPlanner.Plan(request, now plus 2 min)
    LC->>Sink: Expect(ticket, card, run id)
    LC->>Pipe: Register(ticket)
    LC->>WT: start wt.exe with --pipe and --ticket
    LC->>Log: Append(SessionRun)
    LC-->>Shell: session id
    WT->>L: run in a new tab
    L->>Pipe: Hello(ticket, launcher pid)
    Pipe->>Sink: ShimConnected, card shows Launching
    Pipe-->>L: LaunchSpec
    L->>CC: start claude with the spec
    L->>Pipe: Started(session id, pid)
    Pipe->>Sink: Started, card shows Running
```

The shell remembers the new session id on the card and cancels any stop request left for it. From here the card
follows the session through the registry. The run log has one line for the start; the ending comes later, from the
launcher or from the run log being settled.

### A start is refused before it launches

```mermaid
sequenceDiagram
    actor User
    participant Shell as ShellViewModel
    participant LC as LaunchCoordinator
    participant Closures as ProjectClosures
    participant Flag as FlaggedStart
    participant Chains as ChainsViewModel
    User->>Shell: Start
    Shell->>LC: Impediment
    alt Claude Code, the terminal or the launcher is missing
        Shell->>User: Warn(what is missing)
    else
        Shell->>Closures: Holds(settings, card)
        Note over Shell: a closed project's cards are left out, with a warning
        Shell->>Flag: Among(cards)
        alt paused or blocked cards
            Shell->>User: ConfirmFlaggedStart(question)
            User-->>Shell: clear marks, start only the others, or cancel
        end
        Shell->>Chains: Waiting(cards)
        Note over Shell: cards whose inputs are not ready are held for the inputs bar
        Shell->>LC: Launch(card)
        alt its launch is still in flight
            LC-->>Shell: null, LastRefusal says answer its tab
        else headless and refused
            LC-->>Shell: null, LastRefusal and LastBlock
        end
        Shell->>Shell: StartRefusals.Refused, ExplainBlocked
    end
```

Every gate is checked before anything is written or started, and every refusal says why on the board. A card whose
tab is still open at Claude Code's trust question is not started twice: `LaunchesInFlight` holds it until the ticket
ends.

### The terminal will not start

```mermaid
sequenceDiagram
    participant LC as LaunchCoordinator
    participant Proc as IProcessRunner
    participant Refused as RefusedTerminals
    participant Pipe as LaunchPipeServer
    participant Sink as BoardLaunchEventSink
    LC->>Proc: Start(terminal executable, arguments)
    alt Windows refuses the packaged executable
        Proc-->>LC: Win32Exception
        LC->>Refused: Add(executable)
        LC->>Proc: Start(wt.exe alias, same arguments)
        Proc-->>LC: started
    else the alias fails too, or another error
        Proc-->>LC: exception
        LC->>Pipe: Withdraw(ticket)
        LC->>LC: InFlight.Ended, LastRefusal
        LC->>Sink: TicketRefused(ticket, why)
        Sink->>Sink: card shows Ghost
    end
```

Some installs refuse the terminal's own executable to a process that is not the shell. The coordinator then uses the
`wt.exe` alias for the rest of the app's run, and only when that fails too does the card become a ghost, with the
reason on the board.

### The tab never redeems its ticket

```mermaid
sequenceDiagram
    participant Pipe as LaunchPipeServer
    participant L as Theseus.Launcher
    participant Sink as BoardLaunchEventSink
    participant Shell as ShellViewModel
    alt no launcher ever connects
        Pipe->>Pipe: SweepLapsed() every 15 s
        Pipe->>Sink: TicketLapsed(ticket, card)
        Sink->>Sink: card shows Ghost
        Sink->>Shell: StartLost(card, why)
    else the launcher presents a ticket the server does not hold
        L->>Pipe: Hello(ticket)
        Pipe-->>L: Error, unknown or already used
        L->>L: Hold, tab kept open to read
    else the ticket has expired and no sweep has seen it
        L->>Pipe: Hello(ticket)
        Pipe->>Sink: TicketLapsed(ticket, card)
        Sink->>Shell: StartLost(card, why)
        Pipe-->>L: Error, expired
        L->>L: Hold, tab kept open to read
    end
```

A ticket nobody redeems within two minutes lapses, and the card says the start never reached its tab. A launcher that
is refused keeps its tab open, for a limited time, so the user can read why; the log says whether the ticket was
redeemed by another launcher or belongs to a Theseus that has since restarted.

### A launched start opens no session

```mermaid
sequenceDiagram
    participant Ctl as BoardWorkstreamControl
    participant Ref as StartRefusals
    participant From as BoardLaunchEventSink or HeadlessStarts
    participant Shell as ShellViewModel
    participant Lost as LostStart
    Ctl->>Ref: AskedBy(card, the session that asked)
    Ctl-->>Ctl: the call answers "started"
    alt Claude Code ends with an error within two minutes, or the ticket lapses
        From->>Shell: StartLost(card, why, certain)
    else the tab closes, or Claude Code fails later
        From->>Shell: StartLost(card, why, certain only if it never ran)
    else a headless run is refused, or ends before it could work
        From->>Shell: StartLost(card, why, certain)
    end
    Shell->>Lost: Say(card, why, certain)
    Lost->>Lost: what the start took to tell the session waits again, if it was not read (CarriedAnswers)
    opt certain, or its session was never seen to open
        Lost->>Lost: status bar, card History (DidNotStart)
        Lost->>Ref: Refused(card, why)
        Ref->>Ref: the card's face and Waiting for you
        Ref->>Shell: tell the session that asked
    end
```

A start asked for by a session is answered as soon as its tab is launched or its headless run is queued, before anyone
can know whether a session will open. `StartRefusals` therefore remembers who asked until the card's next start, and
tells them when the start comes to nothing, however late. A start refused because an earlier one is still under way
changes neither who is remembered nor the card, and a session seen running later ends the failure. A proposal started as it is made is remembered before its
launch, since its worktrees are made after the call is answered. A tab closed after Claude Code ran may have held a
session or only a question asked before one, such as folder trust, so it counts only when no session was seen to open.

What the start took from the board to tell its session, such as the user's answer to a question, waits again for the
card's next start (`CarriedAnswers`) when the start is known to have failed, when its session was never seen to open, when
the session ended within two minutes of opening, or when a headless run was stopped or opened in a tab before its process
began. A headless run that answered, finished or ran for longer has read it. One that ends as it opens may be told twice, which is better than
never. When the launcher opens a session that died as it resumed again under a new id, what waits for it follows
(`Replaced`). What comes for a card that is still opening is not taken by a second start of it, and follows it to
the session it opens.

What a start carries is kept on disk (`CarriedAnswerStore`, `carried-answers.json`) from before it is taken until its session
has run for two minutes, so a restart of Theseus loses none of it. After a restart nothing says how such a start ended, so
once two minutes have passed it waits again, unless the session is running or wrote to its transcript later than that. A start
made sooner takes it at once.

When the session opened in place of one that died comes to nothing too, and wrote no transcript, the card goes back to the
one before it, so the next start resumes that conversation.

Who asked is kept in memory: when Theseus closes between a start and its failure, nobody is told, and the card shows an
ordinary ended run.

### A resume dies at once

```mermaid
sequenceDiagram
    participant L as ClaudeProcessRunner
    participant CC as Claude Code
    participant Pipe as LaunchPipeServer
    participant Sink as BoardLaunchEventSink
    participant Board as BoardViewModel
    L->>CC: claude --resume session
    L->>Pipe: Started(session, pid)
    CC-->>L: exits non-zero within 5 s
    L->>L: new session id, FirstRun, PromptIfReminted
    L->>Pipe: Reminted(old, new, why)
    Pipe->>Sink: Reminted
    Sink->>Sink: ResumePoint.Remember(card, new id), in its plan file
    Sink->>Board: RememberSession(card, new id)
    L->>CC: claude with the full opening
    L->>Pipe: Started(new session, pid)
```

A resume carries one short line, because the conversation already holds the rest; it also carries the full opening,
for this case. When a resume dies within five seconds (its conversation could not be loaded), the launcher starts a
fresh session with the full opening, and the card follows the new id, in its plan file too, which wins when the board is
read again.

### A session ends in its tab

```mermaid
sequenceDiagram
    actor User
    participant CC as Claude Code
    participant L as Theseus.Launcher
    participant Pipe as LaunchPipeServer
    participant Sink as BoardLaunchEventSink
    participant Log as RunLog
    User->>CC: /exit, or Claude Code crashes
    CC-->>L: exit code
    L->>Pipe: Exited(session, code, duration)
    Pipe->>Sink: Exited
    alt exit code 0
        Sink->>Sink: card shows Ended
    else non-zero
        Sink->>Sink: card shows Ghost
    end
    Sink->>Log: AppendEnd(RunEnd)
    L->>L: exit banner, tab held open after a failure
```

The launcher is the one witness to how a tab session ended, so its report is what the run log records. A failed run
keeps its tab open so the user can read the error.

### A session disappears unreported

```mermaid
sequenceDiagram
    participant Watch as SessionRegistryWatcher
    participant Shell as ShellViewModel
    participant Ends as RunEndings
    participant Log as RunLog
    participant Life as CardLifecycle
    participant Pipe as LaunchPipeServer
    participant Sink as BoardLaunchEventSink
    alt the launcher's pipe breaks first
        Pipe->>Sink: Disconnected(ticket)
        Sink->>Log: AppendEnd(crashed or killed)
    end
    Watch->>Shell: Changed, RefreshInBackground
    Shell->>Ends: Reconcile(runs, live, now)
    alt seen live, then missing on a second refresh
        Ends->>Ends: crashed or killed, when first missed
    else started before watching began, not running
        Ends->>Ends: Theseus was down
    end
    opt any ending found
        Ends->>Log: AppendEnd(every ending found), in one write
    end
    Ends-->>Shell: runs with their endings
    Shell->>Life: For(card, status, live, runs, now)
    Life-->>Shell: Ended or not started today
```

A closed window, a killed process or a shutdown leaves no `Exited` message. `RunEndings` gives such runs an ending,
crashed or killed at the moment it was first missed, once their session has been missing from the registry on two
refreshes, so one slow read never ends a live run. An open run that started before this board began watching and has
no live session is ended as "Theseus was down", since nobody saw how it ended.

### Adopting a session the board lost

```mermaid
sequenceDiagram
    actor User
    participant Shell as ShellViewModel
    participant Lost as LostSessions
    participant Sessions as SessionsViewModel
    participant Plans as PlanStore
    Shell->>Lost: Find(workstreams, live)
    Lost-->>Shell: sessions that belong to a card it does not follow
    Shell->>Shell: card offers Adopt
    alt adopt onto its card
        User->>Shell: AdoptLostCommand
        Shell->>Plans: Remember(card, session id), in the background
    else a running session no card has
        User->>Sessions: New workstream from this session
        Shell->>Plans: AddNew(plan with the session id, taken keys)
    end
    Shell->>Shell: Refresh()
```

A session can run without the board following it: started by hand, or still going after the card was pointed at a
newer session. The board offers to follow it again, or to make a card for it, so nothing runs unseen.

### Stopping a session in a tab

```mermaid
sequenceDiagram
    actor User
    participant Shell as ShellViewModel
    participant Press as StopPress
    participant Exit as SessionExit
    participant Store as StopRequestStore
    participant CC as Claude Code
    participant H as Theseus.Hook
    participant Tab as the session's console
    participant Log as RunLog
    User->>Shell: Stop on a card
    Shell->>Press: Carry(sessions), in the background
    Press->>Press: StopRouting.For(lifecycle, hook installed)
    Press->>Store: Write(PendingStopRequest)
    Press-->>Shell: StoppedSession for each, on the window's thread
    CC->>H: Stop event at the end of its turn
    H->>Store: Waiting(session), then Claim
    H-->>CC: the stop text, exit code 2
    CC->>CC: writes its handoff, then goes idle
    loop each refresh, or the close recheck timer
        Shell->>Shell: SessionClosing.Decide(delivered, handoff, status)
    end
    Shell->>Exit: Type(card, session), in the background
    Exit->>Tab: ConsoleTyping.TypeLine("/exit")
    Exit->>Store: Retire(session)
    Exit->>Log: AppendEnd(closed cleanly)
    CC-->>Shell: the session leaves the registry
```

On a Stop event the hook exits with code 2, which refuses the ending and makes Claude Code read the text as its next
instruction. The shell then waits, re-checking at the moment the quiet period ends rather than waiting for a full
refresh, and types `/exit` only once the handoff is written. Theseus records the clean ending itself, because this is
the one ending it causes and can be sure of.

`StopPress` and `SessionExit` read and write files and wait on terminals, so neither runs on the window's thread. A second
Stop on a session whose stop is under way asks nothing more, and one session that cannot be asked does not hold up the
others: the notice names it and says why, and the pause or stop mark the press put on its card is taken off again. A
stopped project stays stopped.

### Stopping an idle session or one with no hook

```mermaid
sequenceDiagram
    actor User
    participant Shell as ShellViewModel
    participant Store as StopRequestStore
    participant Tab as the session's console
    participant H as Theseus.Hook
    participant Clip as ClipboardText
    User->>Shell: Stop
    alt hook installed, session idle
        Shell->>Store: Write(request)
        Shell->>Tab: type the marker line to wake it
        Tab->>H: UserPromptSubmit
        H->>Store: Claim
        H-->>Tab: the stop text as context
    else hook installed, a question is open
        Shell->>User: answer its question first
    else no hook
        Shell->>Clip: TryCopy(stop text)
        Shell->>Tab: TerminalFocus.FocusSession
        Shell->>User: paste into the tab and press Enter
    end
```

An idle session has no turn to end, so Theseus types a marker line to give it one; the hook recognises the marker and
hands over the stop with it. Without the hook, Theseus cannot reach the session at all, so it puts the text on the
clipboard and brings the tab forward, one card at a time.

### The exit cannot be typed

```mermaid
sequenceDiagram
    actor User
    participant Shell as ShellViewModel
    participant Exit as SessionExit
    participant Typing as ConsoleTyping
    participant Nudge as TabNudge
    participant Store as StopRequestStore
    Shell->>Exit: Type(card, session), in the background
    Exit->>Typing: TypeLine(pid, "/exit")
    alt typed
        Typing-->>Exit: Sent
        Exit->>Store: Retire(session)
    else nothing reached the console
        Typing-->>Exit: no console
        Exit->>Nudge: Nudge(pid, name, "/exit")
        Nudge-->>Exit: Sent, or Refused
    end
    Exit-->>Shell: ExitAttempt, on the window's thread
    alt still not sent
        Shell->>Shell: card shows the exit failed
        Note over Shell,Store: the request stays, so there is still something to do
        User->>Shell: Close now
        Shell->>Exit: Type again
    end
```

A request whose exit never landed is deliberately left in place: nothing was told to exit, so there is still work, and
the card shows the stop stuck at its exit with a Close now action. The request is removed the moment the exit is
typed, so a later Theseus never acts on it a second time.

### A stop meant for an earlier run

```mermaid
sequenceDiagram
    participant Shell as ShellViewModel
    participant Store as StopRequestStore
    participant Closing as SessionClosing
    participant Timing as StopTiming
    Shell->>Store: Delivered(session)
    Store-->>Shell: a request handed over
    Shell->>Closing: Decide(delivered, session started, ...)
    Closing->>Closing: HandedBefore(request, session started)
    Closing-->>Shell: Retire
    Shell->>Store: Retire(session)
    Shell->>Timing: ReportUnfinished(newer session)
```

A session id survives a resume, so a request handed to an earlier run of the session would otherwise close the resumed
one. A request delivered before the running session started is retired, not acted on.

### A card ends itself after its report

```mermaid
sequenceDiagram
    participant Shell as ShellViewModel
    participant Ending as CardEnding
    participant Store as StopRequestStore
    participant Tab as the session's console
    participant Events as CardEventLog
    loop each refresh, for idle cards
        Shell->>Ending: Decide(CardEndingFacts, now)
    end
    alt its role's finishing record is in, and it has been quiet long enough
        Ending-->>Shell: the reason
        Shell->>Store: Write(stop request)
        Shell->>Tab: type the marker line
        Shell->>Events: Append(asked to end, reason)
    else not yet quiet
        Ending-->>Shell: null, recheck when the quiet ends
    end
```

A card that has delivered what it was for is asked to hand over and close like any stopped card, so finished sessions
do not sit idle holding a slot: a verifier once it has filed its report, a scenario writer once its scenarios are
written, and an ordinary card once it has filed every report and handover it owes, or its report is accepted. Nothing ends a project's lead, or a card with a stop or a tell waiting or an open question.

### An idle session is woken, then asked to stop

```mermaid
sequenceDiagram
    participant Shell as ShellViewModel
    participant Idle as IdleSessions
    participant Spell as IdleSpell
    participant Work as MergedWork
    participant Tab as the session's console
    participant Store as StopRequestStore
    loop each refresh, for idle cards not left alone
        Shell->>Idle: Look(idle cards)
        opt idle 5 minutes, and owes a report
            Idle->>Work: LastCommitUtc(git), off the window's thread
            alt merged since its last report
                Idle->>Tab: reminded to report
            end
        end
        Idle->>Spell: Next(now)
        alt idle 30 minutes, not woken in this spell
            Spell-->>Idle: Wake
            Idle->>Tab: say what blocks you, or carry on
        else still idle 30 minutes after the wake
            Spell-->>Idle: AskToStop
            Idle->>Store: Write(stop request)
            Idle->>Tab: type the marker line
        end
    end
```

Only a project's cards are looked at. A lead, and a session with a question open, a lock wait, a stop or tell under way,
a live duty or a workflow running, is left alone; a session running a command does not count as idle. The wake and the
reminder are kept in the card's history, so a restart of Theseus does not repeat them.

### Carrying on after a network error

```mermaid
sequenceDiagram
    participant Shell as ShellViewModel
    participant Tail as TranscriptTail
    participant Err as TransportError
    participant Resume as TransportResume
    participant Tells as SessionTells
    participant Tab as the session's console
    Shell->>Tail: Read(transcript of an idle unattended card)
    Shell->>Err: EndedOn(tail)
    alt the last turn ended on a network error
        Err-->>Shell: when
        Shell->>Resume: NextTryUtc(error time, tries so far)
        alt due
            Shell->>Tells: Queue(carry on)
            Shell->>Tab: type the hand-in marker
        else not yet due
            Shell->>Shell: recheck at the due time
        else six tries spent
            Resume-->>Shell: null, it waits for the user
        end
    end
```

An unattended project should not stop for a network outage. Its idle cards whose last turn ended on a network error
are told to carry on after one minute, then two, four and so on, up to six tries in a row; after that the card waits
for the user.

### Handing work to a running session

```mermaid
sequenceDiagram
    participant Caller as another card's session
    participant Shell as ShellViewModel
    participant Tells as SessionTells
    participant Tab as the session's console
    participant H as Theseus.Hook
    Caller->>Shell: hand in work to a card
    Shell->>Shell: hook installed, card has a session
    Shell->>Tells: Queue(card, from caller, instruction)
    Shell->>Tab: type the hand-in marker
    alt woken
        Tab->>H: UserPromptSubmit
        H->>Tells: Claim
        H-->>Tab: the instruction
    else could not be typed
        Shell-->>Caller: it waits for its next turn, the user must press Enter
    end
```

A tell uses the same machinery as a stop, in its own folder, so it reaches the session on its next turn whether the
board is open or not. If the card starts before the tell is delivered, `TakeForStart` puts it in the opening instead.

### A headless run

```mermaid
sequenceDiagram
    participant LC as LaunchCoordinator
    participant HR as HeadlessRunner
    participant Budget as DayBudget
    participant Proc as HeadlessProcess
    participant Run as HeadlessRun
    participant Ledger as RunLedger
    participant Shell as ShellViewModel
    LC->>LC: plan the spec as for a tab
    LC->>HR: Submit(HeadlessSubmission)
    HR->>HR: HeadlessQueue.Enter, a free slot
    HR->>Budget: Check(budgets, ledger, card, project)
    Budget-->>HR: RunLimits
    HR->>Proc: Start(claude, streamed JSON)
    HR->>Run: Begin(prompt)
    loop each output line
        Proc->>Run: Observe(line), tokens, cost, last line
    end
    loop every 2 s
        Shell->>HR: Tick(), then SyncHeadless
    end
    Proc-->>HR: exited(code)
    HR->>Run: Ended(code, now, made progress)
    HR->>Ledger: Append(RunRecord)
    HR->>HR: BreakerJudge.After, then release the slot
    HR->>Shell: Ended, RefreshInBackground
```

A headless run is planned exactly as a tab's launch, so it keeps the Theseus tools, its folders, its resume and its
handoff; only the process differs. Progress is judged by whether the folders' git heads moved or the session recorded
anything, so a run that spent money and changed nothing counts towards the breaker.

### A headless run cut short when Theseus closes

```mermaid
sequenceDiagram
    participant HR as HeadlessRunner
    participant Cut as RunsCutShort
    participant Begun as begun.jsonl
    participant Ledger as RunLedger
    participant OS as Windows
    Note over HR,Begun: while a run goes
    HR->>Cut: Began(run, processId)
    Cut->>Begun: Append(RunUnderWay), its process and when that started
    Note over HR,OS: Theseus closes, then starts again
    HR->>Cut: RecordEach, at start-up and before a run begins
    Cut->>Ledger: Read, every run ended
    Cut->>Begun: Read, every run begun
    loop each begun run the ledger has no end for
        Cut->>OS: end its process, if it is still that one, and wait up to 5 s
        alt it has ended
            Cut->>Cut: replay its kept output for its cost and tokens
            Cut->>Ledger: Append(RunRecord), outcome CutShort
            Cut->>HR: recorded
        else it has not
            Cut->>Cut: not recorded, so tried again next time
            Note over HR,Cut: its card is refused a run meanwhile
        end
    end
```

A run cut short is dealt with before any new run starts, and its card is refused one while its process is still going, so
one card never has two processes in one session. A begun run that cannot be read or recorded holds up no other run. The
breakers do not count a run cut short: how it would have ended is not known.

### A headless run waits in the queue

```mermaid
sequenceDiagram
    participant LC as LaunchCoordinator
    participant HR as HeadlessRunner
    participant Q as HeadlessQueue
    participant Shell as ShellViewModel
    LC->>HR: Submit(card B)
    HR->>Q: Enter(card B)
    Q-->>HR: position 1, every slot taken
    HR-->>LC: queued at 1
    Shell->>Shell: card B shows queued
    Note over HR: card A's run ends and its slot is released
    HR->>Q: Leave(card A), TakeNext()
    Q-->>HR: card B
    HR->>HR: Begin(card B)
```

The number of slots is a setting, read at every submission. A queued card holds its place across refreshes and starts
as soon as a run ends.

### A headless run is refused

```mermaid
sequenceDiagram
    participant Shell as ShellViewModel
    participant LC as LaunchCoordinator
    participant HR as HeadlessRunner
    participant Budget as DayBudget
    Shell->>LC: Launch(card)
    LC->>HR: Holds(card), Refusal(card)
    alt the card's breaker has tripped
        HR-->>LC: the breaker and what it said
    else the day's budget is spent
        HR->>Budget: Check
        Budget-->>HR: reached, no limits
        HR-->>LC: budget reached
    end
    LC-->>Shell: null, LastRefusal, LastBlock
    Shell->>Shell: AskRefusedStart, offering Reset or Raise budget
```

A refusal is decided before anything is planned, and the board offers the way out where Start was pressed. The same
check runs again when a queued run reaches the front, because the day's spend may have moved while it waited.

### A headless run reaches its cost limit

```mermaid
sequenceDiagram
    participant HR as HeadlessRunner
    participant Run as HeadlessRun
    participant Proc as HeadlessProcess
    participant Ledger as RunLedger
    Proc->>Run: Observe(result with cost)
    HR->>Run: Tick(now)
    Run->>Run: past the stop share of its limit
    Run->>Proc: write the stop text to its input
    Proc-->>HR: exited
    HR->>Ledger: Append(RunRecord, stopped at limit)
    alt it hit its cost cap
        HR->>HR: Begin(hand-off run, small allowance, resume)
        Note over HR,Proc: told to do no more work and write its handoff
        Proc-->>HR: exited
        HR->>Ledger: Append(hand-off RunRecord)
    end
    HR->>HR: Judge, release the slot
```

A run is asked to hand over at a share of its limit (ninety per cent by default). If it reaches its cost cap anyway,
Claude Code ends it mid-work with no handoff, so Theseus resumes it once more with a small separate allowance, only
to write the handoff.

### A headless run overruns or never begins

```mermaid
sequenceDiagram
    participant HR as HeadlessRunner
    participant Run as HeadlessRun
    participant Proc as HeadlessProcess
    participant Ledger as RunLedger
    HR->>Run: Tick(now)
    alt no session began within the start allowance
        Run-->>HR: EndProcess
        HR->>Proc: End()
        Proc-->>HR: exited
        HR->>Ledger: RunRecord, failed start
    else past its time and the grace
        Run->>Run: Interrupt(OverTime)
        Run->>Proc: interrupt on its input
        alt it does not exit
            Run-->>HR: EndProcess
            HR->>Proc: End()
        end
        HR->>Ledger: RunRecord, over time
    end
```

A run that never starts a session, or that will not stop after it is interrupted, is ended by Theseus; nothing headless
can run on unwatched.

### A breaker trips and is reset

```mermaid
sequenceDiagram
    actor User
    participant HR as HeadlessRunner
    participant Judge as BreakerJudge
    participant Shell as ShellViewModel
    participant Board as BoardViewModel
    HR->>Judge: After(card runs since reset, settings, now)
    Judge-->>HR: BreakerTrip
    HR->>Shell: Tripped(card, trip), on the UI thread
    Shell->>Board: card paused, breaker stored, Persist
    Shell->>Shell: the card waits for the user
    User->>Shell: Reset and start
    Shell->>Board: clear the breaker
    Shell->>Shell: StartMany(card)
```

A trip pauses the card and records why on it, so duties and the queue cannot start it again on their own. Reset clears
the count of runs it judges from; the user can reset from the card, from the refusal, or from the list of tripped
breakers.

### Opening a headless run in a tab

```mermaid
sequenceDiagram
    actor User
    participant Shell as ShellViewModel
    participant HR as HeadlessRunner
    participant Board as BoardViewModel
    participant LC as LaunchCoordinator
    User->>Shell: Open in a tab
    Shell->>HR: InterruptAsync(card)
    HR-->>Shell: the run has ended, not judged
    Shell->>Board: RunMode = Tab, Persist
    Shell->>Shell: StartMany(card, Resume)
    Shell->>LC: Launch(card), resumes the same session
```

The user can take over a headless run at any time. The run is interrupted and not judged, and the card is resumed in a
tab with the same conversation.

### Reading the account and the machine

```mermaid
sequenceDiagram
    participant Usage as UsageViewModel
    participant Sched as UsagePollSchedule
    participant Client as OAuthUsageClient
    participant Res as ResourcesViewModel
    participant Sampler as ResourceSampler
    participant Clamp as CoreClampWatch
    loop the usage timer
        Usage->>Sched: MayPollNow
        Usage->>Client: read the account's limits
        alt answered
            Usage->>Sched: RecordSuccess()
        else throttled
            Usage->>Sched: RecordThrottled(), back off up to 30 min
        else failed
            Usage->>Sched: RecordFailure()
        end
    end
    loop the resources timer
        Res->>Sampler: Take(process table, session roots)
        Res->>Clamp: Observe(core sample)
    end
```

Both panels poll on their own timers, registered by `MachineModule`, and are disposed at exit. Usage is never asked for
more often than every three minutes, and backs off from five to thirty minutes when the endpoint throttles.
