# Without Theseus

When this session has no `mcp__theseus__` tools, the method still holds: the project file and the records under
`work/<slug>/` are the whole record, and you keep them by hand. Each Theseus tool the method names, and what to do
instead. "Needs Theseus" means there is no equivalent: skip it, and do not pretend it happened.

Decisions, questions and gates:

- record_decision: a dated row in the project file's Decisions table, by "<workstream> (default, for review)".
- ask_owner, set_waiting: the question, its options and your recommendation in `work/<slug>/questions.md`, and
  "Waiting: owner: <what>" under the criterion it holds. Ask in this tab too, then carry on with what does not depend
  on it.
- accept_spec: only the owner's explicit words accepting the spec count. Quote them in a dated Decisions row before
  you plan.
- gates: read the Decisions table: the spec (a bug's rule) is accepted only if a row quotes the owner accepting its
  current text.
- events: needs Theseus (the board). Read the project file and the Decisions table for what the owner has done since.

The project file:

- tick_criterion, add_objective, set_criteria, record_round: edit the project file by hand, in the shape
  `method/project.md` gives. Adding an objective, setting criteria and recording a round are the owner's acts: do
  them only when the owner asks.
- move_objective, move_criterion, merge_criterion, remove_criterion, merge_objectives, remove_objective: the owner's
  acts on the plan's shape. Ask the owner, naming the change; the owner makes it, and records it as a Decisions row
  naming both places by title. Do not edit the file yourself to make one.
- now_at: needs Theseus. Write the stage you are entering at the top of `work/<slug>/` records as you reach it; the
  stage skills say what each produces.

Reports, workstreams and links:

- report_back: write `work/<slug>/REPORT.md` (/agentic-factory:report), tell the owner it is ready, then stop.
- related: read the handover or brief that started this work; it names the work before and after it.
- propose_workstream, start_workstream: write the new workstream's brief (/agentic-factory:new-workstream) and give
  the owner the command that starts it. Nothing starts a session by itself.
- stop_workstream, pause_workstream, resume_workstream: write the handover (/agentic-factory:handoff); the owner
  stops and starts sessions themselves.
- workstreams, proposal_status, withdraw_proposal, approve_proposal, reject_proposal, link_workstream,
  unlink_workstream: needs Theseus (the board). The briefs and handovers under `work/` are the only links.

Review and tests after each coding step:

- record_review: Theseus starts a review after each coding step. Without it, ask the owner to start a fresh session
  that runs /agentic-factory:review on the diff; its findings go in `work/<slug>/review.md`, and the implementer never
  reviews their own change. Ask it to compare the test files too: an assertion or test deleted, loosened or skipped is a
  finding, unless implementation.md rightly says the test expected the wrong thing, or that it was moved unchanged to a place
  where the reviewer finds it asserting the same.
- record_tests: Theseus starts a test run after each coding step. Without it, run the repo's full suite yourself
  after each coding step and record the commit, the counts and every failure in `work/<slug>/evidence.md`.
- settle_checks: needs Theseus. Without it the lead reads the step's review and evidence after five unsettled rounds, and
  fixes the finding, sends the step back with a note, or asks the owner.

Time and work items:

- start_work, stop_work, time_for: needs Theseus. No time is recorded; never estimate or log a duration yourself.
  If the owner keeps time in a tracker, they log it there.
- record_work_item, name_work_items: needs Theseus. Name each issue and pull request, with its full URL, in the
  handover instead.
- standup_note: needs Theseus. Put what the owner should hear tomorrow at the top of the handover.
- whoami: needs Theseus. The workstream is the one the brief or handover names.

Shared locks and the memory limit:

- locks, lock_acquire, lock_release, rule_resource: needs Theseus. Nothing arbitrates the machine's shared
  resources: run one container-backed suite or whole-solution build at a time, never stop a process another session
  started, and before a large run check that free memory would stay above what the machine needs to keep working
  (Theseus's default floor is 12 GB plus the run's expected size, 4 GB unless known).

Recurring duties:

- set_duty, duties, pause_duty, end_duty: needs Theseus. For work that recurs while this session is open, use Claude
  Code's /loop; for work that must recur after it closes, ask the owner to schedule it.

A verifier card: /agentic-factory:verifier gives the command to start one in a fresh session.
