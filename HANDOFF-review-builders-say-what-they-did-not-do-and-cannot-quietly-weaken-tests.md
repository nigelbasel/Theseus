# Handoff: Review of "Builders say what they did not do, and cannot quietly weaken tests"

Pass 13 reviewed commit adf054a1 against merge base 3293fe81 and accepted spec 31d6814. The review was sent with
`record_review`; the step's `checks.jsonl` shows whether it was kept.

| Item | State |
|---|---|
| 12.1, 12.2 | Fixed |
| New finding | `CSharpConditions.Of` lists only rows of data; `[Ignore]`, `[Test]` and `[TestCaseSource]` cross an existing `#if` unsaid |
| 13.T1 | Not accepted: the note says the test was moved, which is true, not that it expected the wrong thing. The branch's own comparison reports 0 weakenings. The owner needs to settle it |
| Suggestion | `implementation.md` still says 12.1 and 12.2 are not fixed |

Next: a new pass starts once the builder has fixed the finding. Check the new finding's cases (a), (b) and (c) again.
The throwaway probe is in `C:\Users\nigel\AppData\Local\Temp\rev13probe`: `dotnet run -- step.diff`, after making
`step.diff` again from the new commit and with the Debug assemblies built from it.
