# Method kit v0

A small, versioned set of plain files that says how agentic work is run: which stages a piece of work
goes through, who does each, what each produces, and what has to be true before it moves on. Theseus is
built with it (the bootstrap) and will run it for others.

**Version:** `method-v0.4` (2026-12-14). `method-v0.4` divides the rules: the owner's general rules that were still
kept only in their own instructions and memory are written here for any team, and what is one company's (its hosts,
tracker, credentials and layout) goes to that team's own sheet. It adds, together: **Working with the owner**,
**Changes, checks and credentials**, **Projects and shared machines**, nine coding rules, a wider owner-only rung, a
merged branch deleted without asking, and **Pipelines**, where every gate says where a rejection goes and a team may
add its own pipelines. The project file's shape is unchanged, so a project moves up by changing its `Kit:` line.

`method-v0.3` (2026-11-26) added, together: the **decide, record or park** ladder for
unattended work, and the **branch, worktree and merge conventions** the owner had kept in their own instructions, now
written for any developer ("Branches, worktrees and merging", and a wider owner-only rung). It does not change the
project file's shape, so Theseus reads a `Kit:` line of `method-v0.2` or `method-v0.3` alike, and a project moves up
by changing that line.

`method-v0.1` (2026-11-19) was the kit as it stood at the end of stage 0 of the Theseus bootstrap, after six hand-run
changes and 17 lessons. `method-v0.2` (2026-11-20) adds, together:

- the **evidence result block**, a machine-readable `theseus-evidence` block in `evidence.md` ([`project.md`](project.md));
- **P18** (below): a named holdout scenario is run, or verify stays open;
- the **project file's shape tightened** so Theseus can read it: `Kit:` and `Primary branch:` lines, every objective a
  heading with its pipeline and one workstreams table, and the artefacts folder named by the workstream's slug;
- **the owner's gates inside a project** are each workstream's spec (a bug's rule) and the primary branch's pull request
  into the trunk; plan and review become evidence gates (decision 4A).

## What is in it

| File | What it defines |
|---|---|
| [`project.md`](project.md) | The project format: objective, phases, derived objectives, exit gates, workstreams, repos; the owner's gates in a project; the evidence result block |
| [`coding-rules.md`](coding-rules.md) | The coding rules every change keeps and every review checks: names and structure, small classes and no partial splits, behaviour with its state, one type per file, explicit types, braces, no regions, a Program class, and the comment rule |
| [`pipelines/freeform.yaml`](pipelines/freeform.yaml) | Ad hoc work: one stage, no gates. Today's Theseus exactly |
| [`pipelines/feature.yaml`](pipelines/feature.yaml) | research → spec → plan → implement → verify → review → compound |
| [`pipelines/bug.yaml`](pipelines/bug.yaml) | reproduce (failing test first) → rule (only when the fix needs one; the owner's gate, as the bug's spec) → fix → verify, then review and compound when the rule stage ran |
| [`pipelines/examples/migration.yaml`](pipelines/examples/migration.yaml) | An example of a team's own pipeline, not run by Theseus: moving something whole from one place to another, in batches, with a cut-over the owner passes |
| [`pipelines/examples/duty.yaml`](pipelines/examples/duty.yaml) | An example of a team's own pipeline, not run by Theseus: a recurring duty that looks for work, triages it, and hands each finding to the pipeline that fits it |
| *(per repo)* | Each repo keeps its own reviewer rubric, drawn from that codebase's dated decisions, and names it in its `AGENTS.md`. The kit has none: a rubric is the repo's, not the method's. Theseus's is `.agents/reviewer-rubric.md`. A rubric adds to the coding rules and never contradicts them |

## Two modes

- **Standalone (ad hoc).** A card, a session, a handoff. Runs `freeform`. No project file, no artefacts
  folder, no gates, not one more click than Theseus has always needed.
- **Project.** A project file, `project.md` in the project's home folder, sets an objective and phases. Each workstream serves one
  derived objective and runs a pipeline, with gates and evidence. Evidence is always shown when it exists;
  only project gates block on it.

Ad hoc work can be promoted to a project. Its handoff becomes the project's first document.

## Rules that hold everywhere

- **Code keeps the method's coding rules,** `method/coding-rules.md`, in every repo: each rule says why and shows the
  shape. Plans are written to keep them, every review checks a change against them, and a repo's own `AGENTS.md` or
  rubric may add to them but never contradicts them. Where a repo's build can refuse a breach, it does.
- **Plain files, in the repo.** Pipelines, projects and artefacts are text that is reviewed and versioned
  like code.
- **Nothing assumes one repo.** A workstream may change several repos on one branch name, with a worktree
  per repo. Artefacts are per workstream, not per repo (see `project.md`).
- **Autonomy is per repo**, and a workstream runs at the lowest level any of its repos allows. Levels:
  L0 Assist, L1 Prepared, L2 Unattended to PR, L3 Gated merge. Stage 0 runs everything at L0: a person
  starts and accepts every stage.
- **The implementer never judges its own work alone.** Verification includes holdout scenarios the
  implementer cannot see or change, and review is done by a different session or person.
- **Never invent a figure.** Write a bracketed placeholder and list it.
- **Stage times are measured, never estimated.** A stage's start comes from a log line written when it starts, its
  end from the commit that closes it. A time that was not captured is written "[not recorded]". (stop-timing P1;
  agents asked to record times wrote estimates twice in stage 0.)
- **A sub-agent's brief carries the owner's standing rules it needs:** no deletes of any kind (temp files
  included), the exact files it may write, no tracker writes, no commits or pushes, and the holdout's
  off-limits. A sub-agent does not inherit the rules its parent holds. (stop-timing P2.)
- **Stop patching when the edges keep coming.** When fix passes keep uncovering the next edge in the same place (a
  third pass is the signal), stop: record what is known as limits and propose a feature with a spec instead.
  (resumed-stop P10; guard-mentions and resumed-stop both took three passes.)
- **Do not special-case tests to make them pass.** No code that knows it is being tested, no answer written in for a
  test's own input, and no test deleted, loosened or skipped. When a test expects the wrong thing, correct it and say so
  in implementation.md; when the spec and the tests disagree, change neither, and stop and ask.
- **New tests go in a new file,** never beside a reproduction test, so "the reproduction test is unchanged since it
  failed" stays a plain diff check. (resumed-stop P9.)
- **Text a user acts on is checked against its source,** not against the code that prints it: an instruction, the name
  of a setting, a cause to check. Compare it with the spec or the vendor's documentation. (parked-cores P17; twice in one
  day a test asserted the implementer's own wrong words.)
- **A named holdout scenario is run, or verify stays open.** Verify cannot pass while a holdout scenario the spec names
  has not been run by an independent verifier. If nobody can run it, the stage stays open, so the gap shows instead
  of being passed over. The owner is not the relay between sessions: running scenarios is the verifier's job. (P18;
  in stage 0 every spec named scenarios and none was run.)
- **An existing test changes only to correct a wrong expectation.** The change gets its own line in
  `implementation.md` saying what the test asserted and why that was wrong, and the verifier judges whether it is a
  correction or a weakening. (card-branches P12.)
- **No machine paths or card ids in a public repo's records.** Use placeholders (`<scratch>`, `<worktree>`, "the
  workstream log") or a description. Sub-agent briefs carry this rule, and a check in the suite
  (`PublicFilesTests`) fails any change whose `method/` files contain a
  user-profile path, a session scratch path, a drive path with folders, or a card id. (close-step P19;
  every stage 0 record broke it before it existed.)
- **A test of a decision moved out of the UI feeds it the state the caller actually holds,** step by step through the
  sequence it serves, not inputs chosen for convenience. (close-step P22; a test passed because it handed in a request
  the App had already retired.)

- **A child exits once its report is in; its parent restarts it when there is more.** A workstream that reports back
  to the one that proposed it stops once its report is submitted. The parent reads it, and when there is more work it
  restarts the child with `start_workstream` and an instruction ("more work: ..."), or pauses or stops it, through the
  Theseus tools: in a project they reach every card of the project, and a card the owner paused waits for their Allow;
  on the ordinary board only the session's own descendants, cards made from proposals it raised and the owner
  approved. A parent never closes another card's session any other way. (1.1e AC 14 and 17;
  sessions-run-the-project.)
- **Check for a live owner before resuming.** Before taking up work a handoff names, check that no running session owns
  it: the target file's modified time, the board, and a run's journal. Two sessions in one document corrupt it.
- **Full paths and full URLs.** A file is named by its full path, and a pull request, build or tracker item by its URL,
  the first time each is mentioned, with the id beside it. A URL is bare text, not a markdown link, which a terminal may
  show as its label alone.
- **One log per workstream, every line timestamped.** Test and build output is appended, never truncated, to one log
  per workstream, `<logs>/<workstream>.log`, never a session-scoped path, with a banner naming the suite and the time
  at each run, at the runner's most verbose per-test level. Every line a script writes reads
  `[yyyy-MM-dd HH:mm:ss.fff] [<Level>] <<context>> <message>`, the level a full word (`Information`, `Warning`, `Error`).
  Write it at every event, not at the end, and when it has lapsed, backfill it honestly, marked as backfilled.
- **Find a handoff by listing, never by building its name.** A missing file at a guessed path is evidence the name was
  guessed, not that no handoff exists.
- **A live process is not a healthy build.** Watch the build's own log for its failure signatures, and report a step
  whose log has not grown for 90 seconds as a likely stall.
- **Draw what prose explains poorly.** A spec, plan, brief, research note or report includes a Mermaid diagram of
  each of these it describes: the main flow (a flowchart or state diagram), the design (its parts and what calls
  what) and the key interaction across sessions, systems or people (a sequence diagram). Not one per paragraph, and
  never a diagram of a list or of one box. Each diagram follows a sentence saying what it shows, uses the text's own
  names, marks proposed parts as proposed, runs top to bottom where it can and holds one idea; a big picture is split
  under an overview diagram, unless the diagram is itself the deliverable. The text is the authority, and the diagram
  agrees with it. Handoffs, bug fixes and short reports are exempt.

## Branches, worktrees and merging

- **Branches.** A project has one primary branch off the trunk, `<user>/<project>`, which the owner names. Each
  workstream branches off it as `<user>/<workstream>`, never `<user>/<project>/<workstream>`: git cannot hold a branch
  and a folder of branches under one name. With the owner's grant for the project, a workstream creates its branch and
  worktrees, commits, pushes its branch, merges the primary into it and merges it into the primary, without asking.
  It merges into the primary only once its full suite passes and its review is done, then runs the full suite again
  on the merge result and pushes only if that passes: others branch from the primary, so it is always green. Outside
  a project, or without the grant, a session makes no branch or worktree the owner has not named, and asks before
  every push.
- **Worktrees.** A clone stays on its default branch, clean and pull-only: no work is done or committed there. Work is
  done in a worktree, `<work>/<workstream>/<repo>`, one per repo, all on the workstream's one branch name; a team or a
  person may set its own layout. A branch whose work is fully merged into the trunk is deleted, on the server and
  locally, with its worktrees, without asking: the system is left clean. Never the trunk or a primary, never a branch
  with work the trunk does not hold, and never one a live session is still working on. A branch merged only into its
  primary waits for the primary's pull request, or for the board that runs the project, which clears it up once the
  report is accepted and the primary on the server is proved to hold every commit. The trunk guard asks before any other branch deletion, and before deleting a
  branch still checked out in a worktree.
- **Up to date first.** At a session's start, bring the branch up to date with its base (the primary in a project,
  else the trunk) and say what came in. Merging the base in needs no asking; resolving a conflict that changes someone
  else's work does.
- **Verified here, not in CI.** A build reaches CI already known green on the developer's machine: CI agents are shared
  and finite. Suites that start containers or build a whole solution share the machine, so they run under its lock
  when there is one.

## Working unattended: decide, record, or park

Added for `method-v0.3` from the lessons of the 2026-11-24 Bug Fixing night. Overnight, 73 waits held sessions for
about 68 hours of session time, and only 9 of them were truly the owner's call. Most of the rest came from a session
holding a question that a rule already answered, or that it could have answered itself and recorded.

When a session meets a choice it would otherwise ask about, it goes down this ladder:

1. **Owner-only: never decided by a session.**
   - Completing, approving, abandoning or auto-completing a pull request into the trunk, voting on it or changing its
     reviewers, bypassing a branch policy, deleting its source branch as part of completing it, and pushing or
     force-pushing to the trunk, or force-pushing the primary (a guard refuses the trunk's). "Go ahead", "carry on" or "do it" is never this
     authorisation. A session may create a pull request it was asked for, edit its title and description, comment,
     resolve threads it has answered, and read its state.
   - Deleting anything: worktrees, files, records and branches, except a branch whose work is fully merged into the
     trunk and its worktrees (see "Worktrees").
   - Queuing, running, re-running or approving a release or a deploy.
   - Cloning a repository the owner has not asked for.
   - Killing a process that hosts other sessions (a terminal, an editor), or another session's run.
   - Decrypting a tool's protected credential cache to get round a broken command; use the tool's own sign-in.
   - Creating a tracker item. An analysis recommending one, an option picked in a plan, a defect found mid-task and
     "carry on" are none of them the owner's say-so. Transitions, worklogs, comments and links on the item the work
     belongs to are fine.
   - Accepting a spec or a bug's rule, and confirming a report.
   - Changing a standing rule, and naming a new project's primary branch.
   - Machine-wide configuration: drive mappings, PATH and persistent environment variables, the registry, services,
     scheduled tasks, installed software and global tool configuration.
   - Production, secrets, customer data, and every change to shared cloud infrastructure outside its pipeline.
     Generating a secret or writing one to a vault is the owner's too. Read-only queries are fine, through the route
     the team has approved for them. A data fix on a production-like database is a script for a person to run, in a
     transaction with the commit left out, printing counts before and after.
   - A product decision the brief and the project's decisions leave open.
2. **Decide and record.** Anything else, the session decides: it takes the option it would recommend, provided all of
   these hold:
   - it keeps every standing rule;
   - it can be undone before the change merges, because it lives on the workstream's branch or in its own records;
   - it changes no spec, rule or decision the owner has accepted;
   - the facts it rests on are checked against the real system, not remembered.

   It records the choice with `record_decision`, by "<card> (default, for review)". It lists the choice in REPORT.md
   under **Decided without the owner**, with the option it passed over. The owner can overturn it at review.
3. **Park.** When step 1 applies, or step 2's conditions do not hold:
   - The session writes the question with its options and its recommendation, calls `ask_owner`, and records who it
     waits on with `set_waiting`.
   - Then it carries on with every part of the work that does not depend on the answer.
   - When nothing is left, it commits what it has, writes its handoff, calls `report_back` with verdict `partial`, and
     stops. The owner's answer starts it again.

   A session never holds its slot waiting, and never ends a turn on a question written in prose: an ended turn looks
   finished on the board. The question tool holds the session until it is answered, so use it only when the owner is at
   the desk.

Further rules for unattended runs:

- **Check a fact before it becomes a decision or a brief.** Read the tracker's real workflow states (for example its
  transitions for an item), search for tests whose expectations the fix reverses, and check how live code uses what a
  change blocks. A wrong fact written into a brief became the night's longest single wait, at about 10 hours.
- **Once the report is in, stop.** Write the handoff, call `report_back`, and end the session. The owner confirms a
  report on the board, and that needs no live session. Overnight, finished sessions held their slots for about 12 hours.
- **A shared notes repo is committed with care.**
  - Stage only your own paths, never `git add -A`, and commit with `git commit -- <paths>`.
  - If `index.lock` exists, wait and retry with a growing delay, up to five tries. Then record it on your card and carry
    on.
  - Never delete a lock file: another session's commit may be running.
  - If a file you are about to edit is already modified by another session, stop and ask its owner rather than
    commit their work with yours.
- **One refusal is not a ban.** An action the rules allow, refused once by an automatic classifier, is tried again;
  it is not handed to the owner as if it were theirs.
- **A wait is never a sleep.**
  - A locked test or build run is one command line in its own call, because the lock guard reads only that line.
  - Run anything long in the background and wait for it with a monitor's until-loop, not `sleep`.
  - Meanwhile, do the work that does not depend on it.
- **A failed turn is not the end of the work.** When a turn ends on a network or API error, the next session to look,
  or Theseus, resumes it with "carry on where you were". The handoff says where that is.

## Working with the owner

- **The ask comes first, short and explicit.** Anything the owner must do is a direct question, or plain to see in the
  app, never left in a record or at the end of a long report: the owner does not read the records to find it.
- **One decision per question, and each stands alone.** In plain names and product terms, never a plan number or an
  internal name for a mechanism, with the concept explained before the choice.
- **A decision is written out as options with their tradeoffs, then asked with the question tool,** the recommended
  option first. A choice the session is better placed to make is made and recorded, not handed over.
- **"Carry on", "go ahead" and "do it" resume the current item.** They never start the next item, name a branch, or
  authorise anything on the owner-only rung.
- **State assumptions and surface tradeoffs before building.** The decide, record or park ladder decides whether that becomes a question
  or a recorded decision.
- **A passing remark goes into the plan, at its place.** Current work is dropped for it only when the owner says it is
  urgent. Side work that grows into its own thing is proposed as a new workstream.
- **Report live state, not remembered state.** After a resume, a compaction or an interruption, check the real stack,
  locks, claims and destination before reporting them or redoing work; check an approval's live state before saying it
  still waits on the owner. Search the workstream's own worktree, not a primary clone, before concluding something was
  never built.
- **Read how the codebase already does it before putting a choice to the owner.** Most such questions are answered by
  convention.
- **A requirement traced only to documents an agent wrote is probably invented.** Check it with the owner before
  designing around it.
- **Nothing asked for is dropped without saying so.** A page asked for is reachable; a part left out is named, with why.
- **Say at once when work stops moving the number that decides done,** and offer the fastest route to it before
  starting preparatory work.

## Changes, checks and credentials

- **A change is done when its pull request's build is green.** Watch it after every push; a report on a pull request
  includes its latest builds and why one failed, read from the build's own log, never inferred from its configuration.
- **Tests are always run.** A change never leaves with its tests unrun or deferred; when a restriction stands in the
  way, find a way to run them or ask. Before relying on a suite, check that something actually runs it.
- **A failed build followed by a test run that skips the build tests the previous binaries.** Check the build passed.
- **A checker's output is checked too.** A failure is never shown as work in flight. A cheaper model's or a tool's
  answer is checked deterministically, with a sample checked by hand, before it is presented as verified. Review
  effort follows how the work is verified: what can be run is run; a judgement document gets adversarial review.
- **One open pull request per repo per workstream.** Follow-up changes join it; worktrees fanned out for one change are
  merged locally and raised once.
- **A pull request carries only the change.** No plans, analyses, reports or other agent artefacts go into a code
  repo.
- **A defect the change exposes is fixed in it, with a test,** not deferred to another pull request.
- **Customer-facing material uses invented examples,** never real names or data seen in a session.
- **Shared scripts and documents assume no folder layout.** Developers organise their machines as they choose.
- **A design document holds current decisions,** with requirements, the design drawn, and the order of the work;
  never how it got there.
- **Credentials are fetched when used, never stored on the machine,** and never written into a command line: an
  approved command is saved as written. Nothing prints one: `docker compose config` shows build arguments in clear,
  npm logs its argument list, and a curl or git trace logs headers. A secret committed to a repo is revoked first and
  removed second.

## Projects and shared machines

- **Finish one objective before starting the next.** Every unticked criterion shows its progress or exactly what it
  waits on. A criterion deliberately left for later moves to a later objective rather than staying unticked.
- **A workstream's row sits under one objective.**
- **Independent work runs in parallel where resources allow;** the lead decides, without asking.
- **Holding a shared resource's lock means owning all of it.** Start, rebuild or fix whatever it needs, rather than
  deferring to whoever built that part.
- **Cap a test runner's parallelism on a shared machine.** A runner left to start a worker per core starves every other
  session.
- **Stop a build through its own command,** never by killing its engine's processes.
- **On Windows with Git Bash:**
  - `>nul` creates a real file named `nul` that Windows cannot delete normally; use `/dev/null`.
  - `sed -i` turns a CRLF file into LF, so a one-line edit becomes a whole-file diff.
  - A Windows path written through a heredoc can turn `\b` and `\f` into control characters.
  - An environment variable whose value starts with `/` is rewritten into a Windows path for a native program.
  - `grep -i` together with `-F` can crash and look like "no match"; drop one of them.
- **Never rewrite a text file through Windows PowerShell 5.1's `Get-Content`.** It reads UTF-8 without a BOM as ANSI,
  and writing it back double-encodes every non-ASCII character. Use the editor tool, or .NET with an explicit UTF-8
  encoding. Sub-agent briefs carry this rule.
- **The method's names:** a project is an Agentic Factory Project, and each piece of work in it an Agentic Factory
  Workstream.

## Pipelines

A pipeline is a plain file in `pipelines/`: its stages in order, who does each, what each produces, and the gate
before work moves on. A gate says when it passes and, with `rejected_to`, where work goes when it does not. The owner
rejecting a spec sends the workstream back to research, because a spec is rejected when the understanding under it is
wrong; a failed verify or an open review finding goes back to implement.

The feature pipeline, with its rejections:

```mermaid
flowchart TB
    R[research] --> S[spec]
    S --> SG{Owner accepts spec}
    SG -->|accepted| P[plan]
    SG -.->|rejected| R
    P --> PG{plan.md written}
    PG -->|passes| I[implement]
    PG -.->|not yet| P
    I --> V[verify]
    V --> VG{Every result and named scenario passes}
    VG -->|passes| RV[review]
    VG -.->|fails| I
    RV --> RG{No open finding}
    RG -->|passes| C[compound]
    RG -.->|open finding| I
```

The bug pipeline, with its rejections:

```mermaid
flowchart TB
    RP[reproduce: failing test first] --> RPG{Test fails for the reported reason}
    RPG -->|yes, the fix needs a rule| RU[rule]
    RPG -->|yes, no rule needed| F[fix]
    RPG -.->|no| RP
    RU --> RUG{Owner accepts the rule}
    RUG -->|accepted| F
    RUG -.->|rejected| RP
    F --> V[verify]
    V --> VG{Suite green, reproduction test unchanged}
    VG -->|passes, no rule stage ran| D[done]
    VG -->|passes, the rule stage ran| RV[review]
    VG -.->|fails| F
    RV --> RG{No open finding}
    RG -->|passes| C[compound]
    RG -.->|open finding| F
```

**A team may add its own pipelines** for other kinds of work, in the same shape. Two examples ship with the kit, in
`pipelines/examples/`. Theseus runs only the pipelines in `pipelines/` itself, so these are a pattern for a team's own
runner, or to copy into `pipelines/` once Theseus runs pipelines a team adds.

`migration.yaml` moves something whole from one place to another (repositories to another host, say) in batches, with
a cut-over the owner passes:

```mermaid
flowchart TB
    IN[inventory] --> PL[plan]
    PL --> PLG{Owner accepts the plan}
    PLG -->|accepted| MV[move a batch]
    PLG -.->|rejected| IN
    MV --> VF[verify]
    VF --> VFG{Every item of the batch present and working at the destination}
    VFG -->|passes| CO[cut-over]
    VFG -.->|fails| MV
    CO --> COG{Owner passes the cut-over}
    COG -->|passed| RT[retire the old place]
    COG -.->|not yet| MV
```

`duty.yaml` is a recurring duty (a bug-fixing round, say) that looks for work, triages it, and hands each finding to
the pipeline that fits it, a bug to `bug.yaml`:

```mermaid
flowchart TB
    LK[look] --> TR[triage]
    TR --> TRG{Each finding placed, with its evidence}
    TRG -->|passes| HO[hand over each finding]
    TRG -.->|unplaced| LK
    HO --> RC[record the round]
    HO -.-> BUG[[a bug: the bug pipeline]]
```

## Decisions recorded here

| Date | Decision | By |
|---|---|---|
| 2026-11-18 | The kit lives in the Theseus repo under `method/` for now; it may move to its own repo later | Owner |
| 2026-11-18 | Work artefacts go in top-level `work/<issue>/`, retrospectives in `bootstrap/`, both outside the `docs/` Pages site (superseded 2026-11-20, below) | Owner |
| 2026-11-18 | Holdout scenarios live in a separate private repository, which implementing sessions are refused access to | Owner |
| 2026-11-18 | Projects sit above workstreams; standalone workstreams are unchanged; both may span repos | Owner |
| 2026-11-19 | The kit stays generic in `method/` on GitHub for now, ships with Theseus as the default, and moves only if other team members start using it. A repo's own rubric and AGENTS.md live in that repo | Owner |
| 2026-11-20 | Every project's records (its `project.md`, `work/<slug>/` and retrospectives) live in a project home folder outside any code repo, one subfolder of the projects folder per project; a code repo holds code only. `method/starter/` holds the files a new project begins with. Supersedes the 2026-11-18 row on `work/` and `bootstrap/` | Owner |
| 2026-11-20 | Inside a project the owner's gates are each workstream's spec (a bug's rule) and the primary branch's pull request into the trunk, which passes when the owner merges it; plan and review pass on evidence (decision 4A, released in `method-v0.2`) | Owner |
| 2026-11-20 | The evidence result block is JSON in a fenced `theseus-evidence` block; its `gates` field is information only, never proof | Owner |
| 2026-11-26 | The owner's branch, worktree, merge, logging and permission conventions are the method's defaults for everyone (`method-v0.3`); estate-specific rules stay in each team's own sheet, and coding standards in each repo's rubric (coding standards superseded 2026-12-03, below) | Owner |
| 2026-12-03 | The coding rules live in the method, in one file every review checks, so a colleague installing the method gets the same rules; a repo's AGENTS.md refers to it rather than repeating it | Owner |
| 2026-12-14 | Rules are divided by a written test: the method holds what holds for any team on any stack; a team's own sheet holds what names its systems, hosts, tracker, layout or credentials; a general rule with a team's figure is split (`method-v0.4`) | Owner |
| 2026-12-14 | A branch whose work is fully merged is deleted with its worktrees without asking; every other delete still asks | Owner |
| 2026-12-14 | Read-only queries on production-like data go through the team's approved route; a decision is written as options with tradeoffs and asked with the question tool | Owner |
| 2026-12-14 | Every gate says where a rejection goes, and a team may add its own pipelines | Owner |
| 2026-12-14 | "Fully merged" means merged into the trunk: a guard can prove that, but cannot tell a primary from another branch, so a branch merged only into its primary is asked about until the primary reaches the trunk | Workstream default, for the owner's review |
| 2026-12-28 | In a project with branch rules, the board that runs it clears up a finished workstream's branch once the server's primary holds it: unlike the guard, it knows the primary | Owner |

## Open questions

- **Setting up the method.** Proposed (not decided): ad hoc work needs no setup; authoring a repo's
  AGENTS.md, a project file or a pipeline is done by an agent started from Theseus, reviewed as a pull
  request, rather than in a form; Theseus's UI is for seeing where work is, its evidence, and approving
  gates and promotions; Theseus reports malformed method files rather than ignoring them.
- **Where the kit lives long-term:** here for now (decided 2026-11-19); revisit when other team members use it.
- **Pinning, by hand for now:** a project names the kit version it follows, as a `Kit:` line in its project file, so
  a change to the kit does not reach a running project unannounced. Versions are git tags `method-v<major>.<minor>`
  in this repo, separate from app releases; the first is `method-v0.1` (2026-11-19). A project moves to a newer
  version deliberately. From `method-v0.2` Theseus reads the `Kit:` line: a project still at `method-v0.1` is shown as
  pinned to it and not read further.
- **L1 Prepared:** [definition not yet written].
