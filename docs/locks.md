# Locks

[Help home](index.md)

Many sessions share one machine. Some jobs cannot safely run at the same time, so Theseus holds the
machine's shared **resources** and grants each request the ones it needs, all at once or not at all.

| Resource | Capacity | Protects |
|---|---|---|
| **sql-containers** | 1 | SQL Server test containers. Two container-backed suites at once starve each other and fail in ways that look like real defects. |
| **cpu-build** | slots, 1 until measured | Whole-solution builds. |
| **docker-build** | 1 | Docker image builds and the package restore inside them. |
| **compose:&lt;project&gt;** | 1 each | One docker compose project, by name. Two projects with different names do not clash. |
| **port:&lt;n&gt;** | 1 each | A host port a stack publishes. |
| **worktree:&lt;path&gt;** | 1 each | A source tree's build output. Two builds in one tree corrupt each other. |
| **dev-stack** | 1 | The shared local docker stack. |
| **llama** | 1 | The local model server on port 8090. |
| **memory** | any number | Nothing: a run that waits only for free memory, and runs beside every other. |

The table lives in `resources.json` in Theseus's data folder. A request may name a resource the table
does not know; it is held alone, clashing with everything, until the **arbiter** rules on it.

Three lock names stand for a set of resources. **tests** means `sql-containers`, every `cpu-build` slot and
`docker-build` together. **dev-stack** and **llama** are one resource each.

## How sessions ask

- Builds and container suites go through `~/.claude/bin/ndc-test-lock.sh`. Theseus works out from the
  command what it needs, so a solution build holds a build slot and its source tree, and a
  persistence suite holds the SQL containers and its tree. A build in one tree can run beside a suite
  in another. `--scope <resource>,...` adds resources to what the command needs, never fewer, and
  `--lock <name>` asks for one of the named sets above.
- `run` refuses at once when what it needs is busy, unless `NDC_TEST_LOCK_WAIT=<seconds>` lets it queue that long.
  For a longer wait, `ndc-test-lock.sh wait "<who>" "<label>" -- <command>` keeps a place in the queue and prints a
  token when granted, and `run --token <token> -- <command>` takes the grant up. It must do so within two minutes, or
  the grant passes to the next in line. `status` lists every lock and queue. `release <token>` lets go of a lock or
  leaves its queue, and `leave "<who>" "<label>"` leaves a queue without the token, but never releases a held lock.
- A session Theseus launched queues with `ndc-test-lock.sh queue "<who>" "<label>" -- <command>` instead. It returns at
  once with a token and leaves nothing running, so nothing waiting can be stopped. Theseus keeps the place for as long
  as the session lives, and when it is granted, tells the session with its next turn, waking it if it is idle. The
  session then has ten minutes to start `run --token <token> -- <command>` before the grant passes on. `wait` is for
  sessions Theseus did not launch; called from one it did, it queues instead.
- `ndc-test-lock.sh steps "<who>" "<label>" -- <build> ::: <unit suite> ::: <container suite>` runs
  each command under its own hold and releases it after; later steps keep the sequence's place.
  Chaining commands with `&&` holds everything they need for the whole chain.
- For anything held across many commands, a session calls `lock_acquire` with a scope, such as
  `["dev-stack"]` or `["compose:members-hub", "port:8080"]`, and `lock_release` when done.

If what a request needs is busy, it joins one queue, in order. A later request may go ahead of an
earlier one only if it needs nothing the earlier one waits for, or twice at most; after that, what the
earlier one needs is held back for it. A session never asks a holder to give way, and never stops
another session's process.

**The same run twice.** When a card, or a verifier of that card, asks to run a command on a commit
that is already waiting or running, it is refused and told to wait for the first. `status` shows
how recent runs ended. `--again` asks for a second run on purpose, such as for a flaky test.

## Theseus records each run

Every command run through the script is recorded, whether or not it takes a lock: the card, the commit, whether files
differed from it, the command, how it ended and its exit code. The record is kept in `test-runs.jsonl` in Theseus's data
folder, so it outlives a restart.

- **The counts come from the runner's own result file.** A `dotnet test` is given a trx logger, beside any logger it
  already has, unless `global.json` picks Microsoft.Testing.Platform, which refuses it. For any other runner, or a
  `dotnet test` inside another command, name the file it writes with `--results <file>`: trx and JUnit XML are read, and
  only a file written during the run. With no such file, only the exit code is recorded.
- **`--no-lock` runs a command without taking a lock**, only so that it is recorded:
  `ndc-test-lock.sh run "<who>" "<label>" --no-lock -- <command>`. It waits for nobody, only for free memory where the
  command needs that. It is refused for a command that needs something shared, such as a container suite or a solution
  build.
- **`--scenario "<name>"`** is for a Tests card or a verifier: the command decides that hidden scenario, and exit code 0
  means it passed. Theseus keeps the name, the counts and the exit code, and never the command or the tests' names. When a
  command failed and passed when run again on the same commit, you are told how many runs failed first. Give it to `queue` and to `run --token` alike.
- **`--replaces <run>`** is for a command that was wrong, such as a mistyped project: the right command, run with it, stands
  in the place of the run it names. You are shown that a run was replaced. A suite's run whose tests finished cannot be replaced; a hidden
  scenario's run can be replaced however it ended. The right command must run on the same commit.
- At the end the script prints what was recorded, such as `Recorded by Theseus: 4,612 run, 0 failed, exit 0 (run 5f0c…).` If
  Theseus is restarting it keeps trying for two minutes. When it has no record it says so.
- The trx file the script asked for is removed once Theseus has read it. Give `--results-directory` to keep it.
- Which tests ran is kept for the latest 200 runs, to hold a report against; the figures of every run are kept.

What the records are held against is in [Verifying with holdouts](holdouts.md) and the
[factory guide](factory-guide.md#what-theseus-records-and-what-is-a-sessions-word).

## Memory

A test run or build is granted only while the machine keeps enough memory free for it. Theseus grants it when free
memory is at least a **floor** (12 GB) plus the run's expected size, plus what runs it has just granted are still expected
to take. Claude Code stops sessions' background commands when the machine is critically low on memory, so a run
granted into too little memory, and every wait beside it, could be stopped part way.

A run's expected size is 4 GB unless its label has a size of its own. Runs are granted memory in queue order, so a
large run is not passed for ever by small ones. Session holds, such as the dev stack, are not held back for memory.

Theseus's own test suites start no containers, so they take no lock and run beside any other suite. They still start
through the script, so that they wait for memory: the tests-lock guard refuses one started any other way.

The Locks panel and `status` always show the machine's free and total memory. While a run is held back, its waiters are told why, and the Locks panel shows **Held back for memory**: how much is free,
how much the run needs, and the programs holding the most, such as the WSL machine Docker's containers run in. It is
granted within 15 seconds of memory being free.

Each run's peak, how far free memory fell while it held, is recorded in the lock history and shown by `status`. Set the
floor and the sizes in `lock-memory.json` in Theseus's data folder, then restart Theseus:

```json
{ "FloorGb": 12, "DefaultSuiteGb": 4, "SuitesGb": { "<suite label>": 6 } }
```

A label's size also covers the steps of a sequence that starts with that label.

## Deadlocks


A wait cycle can only form across two requests from one session: holding one thing while a command
asks for another. Theseus checks every request that would wait. If it could never be granted,
because the sessions involved would wait on each other for ever, it is refused at once, saying who
holds what. Nothing is stopped. Each refusal is listed on the Locks panel under **Stopped deadlocks**.
Ask for everything you need in one request.

## The Locks panel

The lock button on the toolbar, or **View > Locks panel** (F8), opens the Locks panel. It shares the side panel with
**Chains** and **Waiting for you**; the bar at its top switches between them. It has a row for each resource: its capacity,
who holds how much of it and for how long, and who waits, in order. A request for several resources
shows on each of them. Only you reorder the queue, cancel a request or release a hold, from this
panel.

Each resource folds to one line: its name and its state, such as *free*, *held by 2 · 3 waiting* or
*1 deadlock stopped*. Select a line, or press Right on it, to unfold its holds, its queue and what you can
do; Left folds it again. The queue under a resource folds on its own, so a long one can be put away. The
sections below the resources fold the same way. **Unfold all** and **Fold all** at the top of the
panel open or fold everything (also under **View > Side panels**), and the panel remembers what you left open.

A hold taken by a session that has been idle for 30 minutes, or whose session has gone, shows amber
with how long, for you to release. Nothing releases it by itself. A folded line says so too: **⚠ idle**
for such a hold, **⚠ long** for one held over 90 minutes.

**Rulings** lists what the arbiter ruled, with **Overturn**. The arbiter is a card you name in Options; its sessions
rule with the `rule_resource` tool, saying the resource's capacity and what it clashes with. **Not ruled on yet** lists resources
requests have named that the table does not know.

The toolbar count turns amber when a hold has lasted over 90 minutes, when a session hold is amber,
or when a test container is running that no session owns.

If a session holding SQL containers dies without releasing them, Theseus ends its test hosts,
removes the test containers it started, and grants the next in line.

If Theseus is not running, nothing is granted, and sessions wait.

## When the machine sleeps

A waiting request has to keep asking, or it loses its place. Silence is counted only in time Theseus
itself was awake: after the machine sleeps, nobody in the queue is dropped for having been asleep too.

## Options

The lock client and the command classes install with the **tests-lock guard**, in Options, **Guards**. Runs are
recorded once the installed client is this version: install it again after an update.
**Advanced** has the **Lock arbiter**: the card whose sessions may rule on a resource the table does
not know. With no arbiter, unknown resources stay held alone.

## When Theseus stops or restarts

Theseus writes a small status file when it starts and when it closes, because once it has stopped it
can tell sessions nothing itself. Sessions learn from that file:

- A session that calls one of Theseus's tools while Theseus is down is told why the call failed, such
  as "Theseus is not running: it was closed at 17:20" or "it stopped unexpectedly", instead of seeing
  only a connection error.
- The next time you type into a session after Theseus stopped or restarted, it is told once. After a
  restart it is told that any lock it held has gone, and to ask you to run `/mcp` if Theseus's tools
  fail to reconnect.
- The test lock script says the same when it cannot reach Theseus.
