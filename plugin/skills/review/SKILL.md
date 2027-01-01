---
name: review
description: The review and compound stages. Use, in a session other than the implementer's, to review a workstream's diff against its spec and the repo's reviewer rubric, then to write the lessons for the method.
---

# Review, then compound

**Pipelines:** feature, stages `review` and `compound`; bug, `review` only when its rule stage ran,
and `compound` always
(`${CLAUDE_PLUGIN_ROOT}/method/pipelines/`). Role: reviewer, **independent of the implementer**.

## Review

**Inputs:** the diff in each repo, `spec.md` (a bug's `fix.md`), `evidence.md`, and the reviewer rubric of each repo,
which its `AGENTS.md` names. If a repo has no rubric, say so, and review against the spec and the repo's own
conventions.

Check every changed file against the method's coding rules too (`${CLAUDE_PLUGIN_ROOT}/method/coding-rules.md`), whatever the repo's own
conventions say.

**Compare the change with the spec version the owner accepted**, not with a later edit of it, and record as a scope finding
each refactor nobody asked for, disabled test, feature the spec does not have, and duplicated piece of code. A test whose
assertions were deleted or loosened, or that is newly skipped, is a finding unless `implementation.md` says why the old test
expected the wrong thing, and you agree, or says it was moved unchanged and where it is now, and you read it there and it asserts
the same.

**A change that adds or moves a command** (a menu item, a toolbar button, a shortcut) names the platform guideline it
follows, by its URL. Open it and check that the change does what it says. A missing guideline, or one the change does not
follow, is a finding.

**Produces:** `work/<slug>/review.md`: findings, each citing the spec line, the rubric item or the coding rule it
breaks, with the file and line. A finding is either fixed in code or explicitly accepted by the owner.

**Gate:** evidence, and blocking: review.md has no open finding, and the compound stage has been reached.

## Compound

**Produces:** `work/<slug>/lessons.md`: what the method caught, what it missed, and what to change in a pipeline, the
rubric or `AGENTS.md` so it is caught next time. Changes to the method are **proposals only**, in a separate commit;
the owner decides.

Every feature and bug owes its lessons before it can show as Done. When the work taught nothing the method should keep,
skip the stage with the reason: `now_at("Lessons", "skipped: <reason>")`, or a line `Lessons: <reason>` in
`work/<slug>/skipped.md`.

With Theseus, call `now_at("Review", ...)`, then `now_at("Lessons", ...)`, on entering each.
