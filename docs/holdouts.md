# Verifying with holdouts

[Help home](index.md)

Holdout scenarios are checks your changes are judged by that the sessions doing the work never see. They live in a
private repository of your own. A **verifier card** runs them for you and reports back only a verdict, so the session
that made the change learns whether it passed, not what the check was.

## Setting it up

Nothing needs setting. Each project's holdout folder is found by convention, in this order:

1. a folder you chose for the project in its **Project properties**, on the **Holdouts** tab;
2. the holdout repository the project's `project.md` records, as a row of its Repos table whose role says holdout,
   cloned beside the project's home code repo;
3. a folder named after the home code repo with `-holdout`, beside its clone: the clone of `Theseus` at
   `...\Theseus` gives `...\Theseus-holdout`. The home repo is the first code repo in the project's Repos table (not a
   `local/` notes folder or a wildcard). Its clone is found among the folders the project's cards work in, then in the
   worktrees folder, then in the paths the project's records name; a worktree leads to its primary clone;
4. otherwise Theseus's own, `%LOCALAPPDATA%\Theseus\holdouts\<project folder name>\`, made the first time it is used as a
   local git repository, so the scenarios keep a history with no remote. Cards in no project always use
   `holdouts\ad-hoc`.

A folder you chose, or a recorded repository whose clone is not there, is never replaced by Theseus's own. Until it is
there, **Independent check…** is disabled and says what is missing.

The **Holdouts** tab of **Project properties** shows the project's folder and how it was found, with **Change…** and
**Reset**. On Theseus's own folder, **Use a private repository…** adds a remote of yours when you press OK. Change the
folder only if you understand what the guard then protects; a whole drive or a relative path is refused.
**Tools > Options**, on the **Guards** tab, lists every project's folder and how it was found, with a button that opens
that project's **Project properties**.

Theseus writes the folders to `%LOCALAPPDATA%\Theseus\holdout-folders.json`, which the guard reads. A new folder is
listed there before Theseus uses it. If that cannot be done yet, a step's tests are not started, and the board says why and
offers to start them again. A folder once listed stays listed, so a change of convention never leaves its scenarios
unguarded. If the file is damaged, Theseus makes it again from its backup and the folders it knows, keeps the damaged copy
beside it, and says so on the board. The guard also treats any folder named `<something>-holdout` as a holdout, however a session names it.

To keep a project's scenarios in a private repository of your own, clone it beside the project's home repo as
`<repo>-holdout`, record it in the Repos table of `project.md`, or choose it with **Change…**. Then set **Holdout remote
address** in **Tools > Options > Advanced** to where it lives, such as `host/owner/repo` or the URL you clone it by (one
address for all projects). The guard refuses its https, SSH and `owner/repo` forms alike.

## Installing the guard

**Tools > Options, Guards** shows the holdout guard beside the trunk and tests-lock guards, which install the same way:
*Not installed*, *Up to date*, or when an older one was installed. **Install** copies this Theseus's guard to where your Claude Code hook runs it (by default
`bin\holdout-guard.js` in your Claude Code folder), keeps the copy it replaces as `holdout-guard.js.previous`, then
checks it on a folder made for the check: a session with no role must be refused a read of the holdout, and a verifier
allowed it. **Undo** puts the previous copy back. If Claude Code's settings do not run the guard at all, Options says so;
**Add the hook entry…** shows the exact change to `settings.json` and makes it only if you agree, keeping the old file
as `settings.json.previous`. Hooks are read as a session starts, so a newly registered hook guards sessions started
after it. The guard reads the folders and the address from Theseus's files, so it holds no path of its own.

The board names any guard that is missing, out of date or not run, once for each change: after an update that brings
a newer guard, it says so again.

With the guard installed, a session with no role is refused reading, searching or fetching in the holdout. A verifier
can read the scenarios and write only its report and its handoff, in the holdout's `results` folder. No session runs a
shell command inside a holdout folder, and none writes Theseus's own settings, board or `holdout-folders.json`, the
installed guard or its previous copy, or Claude Code's `settings.json`, with the file tools; the rest of the Claude Code
folder stays writable. A session started with `THESEUS_HOLDOUT_AUTHOR=1` can change the scenarios. With no folder chosen, the guard covers the whole default holdouts folder in the same way.

The guard is a tripwire against accidents, not a wall. It reads the paths, commands and addresses a tool is given, and
the session's working directory, and reads each word of a shell command as a path from where it runs, so `../holdout`
counts as naming the holdout. A search rooted in a folder above the holdout is not refused, so it could return
scenario lines; and a shell command that builds a path the guard cannot see (a variable of its own, a short 8.3 name,
a quote inside a name) can still do what the file tools are refused.

## Writing the scenarios

While a project has no scenarios yet, **Independent check…** is disabled and says "No holdout scenarios for this
project yet". Write them in the project's holdout folder yourself, or in a session you start with
`THESEUS_HOLDOUT_AUTHOR=1` set: that is the one kind of session the guard lets write there. It writes scenarios, never
code.

Each scenario names the work it checks in a line of its own, such as `Checks: verifier-runs, close-step`, giving each
piece of work by its slug (or a card in no project by its key). Theseus reads those lines, and makes a verifier only for
a build some scenario names: otherwise **Independent check…** says "No holdout scenario names <slug>". So one folder's
scenarios never judge work they were not written for.

## Verifying a change

In a project, every coding step is reviewed and tested by Theseus itself. When the step's session says its change is
ready (it moves to Verify or Review, or reports back), Theseus makes two cards beneath it, **Review: <step>** and
**Tests: <step>**, and starts both. Nobody writes them and nobody starts them.

- The **Review** card is a session that did not write the code. It reads the branch's diff against the step's brief,
  its spec and the reviewer rubric, and always checks readability: clear names and structure, small classes, no class
  split into partial files to shorten it, minimal comments, and any comment that disagrees with the code, restates it
  or records a plan. Each finding has its kind.
- The **Tests** card runs the full suite, runs each failing test again on the commit the step started from or last
  merged, and counts only those that pass there; the project's lead is told of the others. Then it runs the hidden
  scenarios whose Checks line names the step. It reads the scenarios as a verifier does, writes its details to the
  holdout's `results` folder, and reports only each scenario's name, pass or fail, and one line. It works
  in a throwaway copy of the step's own git worktree, at the step's commit, in Theseus's own scratch folder,
  `Theseus-scratch` beside its data folder. It builds and tests only there, so the step's own builds never find a file
  locked by it, and it may break the change there to show the tests catch it, or add a scratch test. That copy is the
  only new place it may write. A step in several repos has its first repo copied and tested, and a step worked in no
  worktree of its own is tested in its card's folder. The copy is made afresh each time its tests start, and is removed once the pass is in or cannot go on and the card's session has ended, and
  any left from a step with no pass under way is removed once the board is open.

The Review card runs in the folder where the step's branch is checked out, its own worktree; it reads, and builds
nothing. If the copy cannot be made, the review starts and the tests do not, and the pass is stalled with why. If either cannot be made or
started, the pass is not left looking under way: the step's box says why, and one line in **Waits for you** offers
**Start again**, which plans both cards afresh and starts whichever half has not reported, and **Clear the pass**, which
drops it so none is under way. The same happens to a pass whose card is missing, or has stopped without recording its
half. The step's box offers both, and **Independent check…** too, while the pass is stalled.

When both have recorded a pass, the step is told the result. If the pass found nothing to fix and no test counted against it,
the step finishes by itself: it merges and reports, and its report carries the checks, for example "Review: 3 passes,
7 findings, all fixed · Tests: 4,612 run, 0 failed". Otherwise the step is told each finding and failure, fixes them and
asks for the next pass. After five passes that do not settle, the step is paused and the project's lead is told what was
last found. The lead fixes it and runs the checks again, or sends the card back with a note. Only when the lead says the
step needs your decision does one line in **Waits for you** say why, in the lead's words, what was last found and whether
anything has been committed since. When the project has no lead, or its lead is not running, you are asked straight away. Choose one:

- **Run review and tests again** starts another pass now, on the work as it is committed.
- **Accept as it stands…** asks for your reason, closes the step's review and tests, and tells it to merge and report.
- **Send back with a note…** gives the step your note and starts it again.
- **Stop the card** leaves it paused by you until you let it go on. A session that wants it started asks you.

If something else holds the step, because you marked it blocked for example, the first three are off and say why; so are accepting and sending back while its session is still handing over and closing. Resuming
the card any other way also answers the question: when it next runs, it fixes what was last found and asks for another
pass.

The step's box and its card on the projects kanban show the same line, and the **Checks** section of its Properties
lists every pass: the commit checked, each finding with its kind and whether it was fixed, the tests run and failed,
each hidden scenario's verdict, and the reviewer's comments in full. Beside the tests is what Theseus recorded of the
runs itself. A result that disagrees with a recorded run is refused, and one Theseus did not record is marked **the
session's word**. A hidden scenario run through the lock script with `--scenario` is recorded from its exit code, and
its verdict cannot say passed when the run failed. The passes are kept in `checks.jsonl` in the
step's records folder.

For a card in no project, or to have any card checked again outside its step's passes, use **Independent check…**:

1. Choose **Independent check…** from the card's menu, or tick the card and use
   **Workstream ▸ Independent check…**.
2. A new card, **Verify: <card title>**, appears beside it, linked both ways. It runs in the checked card's folder, so
   it can build and run the change, with the holdout folder in reach for reading the scenarios. Theseus starts it at
   once. A verifier that is neither running nor starting and has not reported, after a failed start or a restart of
   Theseus, shows in the build's Waits line with **Start again**. A build stays checked from the moment its verifier is
   made until it reports or is archived, so it gets no second verifier, and a card already starting (its tab perhaps
   asking whether to trust its folder) is not started again while Theseus runs.
3. Its session runs the scenarios whose Checks line names the change, and asks you in its own tab for any step only
   a person can do. It writes the details to a dated file in the holdout's `results` folder, and reports back to the
   checked card with only each scenario's name, pass or fail, and one line.
4. Read the report on the board and confirm it. The summary the report window opens on shows, under Review and tests, each
   scenario Theseus recorded and how its run ended; a scenario it does not name there is the session's word. Confirming a verifier's report also stops the verifier card, the same
   way Stop does; it closes once it has handed over and gone quiet.

Commit and push the `results` files yourself, as you do any change to the holdout repository.
