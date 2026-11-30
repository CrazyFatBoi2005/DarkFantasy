---
name: feature-review-and-fix
description: Review and improve an implemented, approved feature for architectural fit, correctness, performance, and meaningful test coverage. Use when the user accepts a feature and requests a quality pass, or invokes this skill to review and fix it. Respect review-only requests; approval of a concept alone does not trigger implementation.
---

# Feature review and fix

Bring an implemented feature to a reviewable, verified state while preserving its approved behavior. Default to fixing confirmed issues within the feature's scope when this workflow is requested. Do not request repeated approval for routine local fixes. If the user requests review only, report findings without modifying files.

## Establish scope

- Read applicable repository instructions and identify the approved behavior and acceptance criteria from the conversation, task, or design documents. Separate accepted decisions from proposals. Ask only when ambiguity changes the necessary fix; continue independent inspection meanwhile.
- Inspect repository state before editing. Identify the feature's actual diff: merge-base for branch work, staged and unstaged changes, and relevant untracked files. Do not assume HEAD contains all work or that every dirty file belongs to this feature. Record the baseline and preserve other work.
- Use project discovery tools when required, including CodeGraph in indexed repositories. Follow repository worktree rules, including Herdr where required. Do not create branches unnecessarily.
- Trace changed entry points, their callers, state ownership, and affected integrations. A diff alone is insufficient evidence of a defect. If no implementation exists, explain that and do not invent an implementation under the guise of review.

## Review priorities

Evaluate concrete risks, not conformity to an abstract ideal:

1. **Correctness and contracts:** approved behavior, edge cases, error paths, resource lifetime, cancellation, ordering, state transitions, persistence and compatibility. Include security concerns when the feature crosses trust boundaries.
2. **Architecture:** fit with existing boundaries, dependency direction, responsibility and state ownership; duplicated business rules, hidden coupling, and unnecessary abstractions. Prefer the smallest coherent change. Do not introduce a new framework or split classes solely to satisfy a pattern.
3. **Performance:** examine actual hot paths, repeated work, allocation, I/O, data access, and scaling. Use existing profiling or a representative measurement for material optimization claims. Distinguish measured bottlenecks from static risks. Do not claim a speedup without comparable before/after evidence or trade correctness for hypothetical savings.
4. **Verification:** identify which observable behaviors and regressions current tests cover, and what meaningful gaps remain. Avoid tests that merely mirror the implementation or assert incidental formatting and private structure.

Each actionable finding needs a location, a concrete failure scenario or maintainability cost, supporting evidence, and a proportionate fix. Separate confirmed defects from uncertain hypotheses and optional preferences. Prioritize broken behavior and regression risk before cleanup.

## Fix and verify

- Apply confirmed, in-scope fixes; preserve approved public behavior and compatibility. A refactor should not silently change gameplay, balance, UX, data contracts, or persistence.
- If a correction requires a material product decision or broad migration beyond the feature, describe the specific choice and ask for it while finishing independent in-scope work. Do not use this as a blanket approval gate.
- For a nontrivial bug, add a focused regression test and establish that it fails for the original defect when practical. Test normal behavior and the relevant boundary or failure case. Use integration or runtime checks where unit tests cannot validate the risk. Do not mandate new tests for trivial, low-impact edits.
- Run repository-required checks and the tests appropriate to the changed behavior, then the relevant build/compile checks. Separate pre-existing failures from regressions using evidence; do not merely assume failures are unrelated.
- Re-read the final diff for scope drift, compatibility, and new failure modes. Repeat review and verification only for new changes or unresolved issues. Stop when in-scope findings are resolved and relevant checks pass, or explicitly report the remaining blocker.
- Do not treat missing tools or unavailable runtime tests as success. Record precisely what was run, its result, what remains unverified, and how to finish verification. Do not commit, push, merge, deploy, or send external messages unless separately authorized.

## Unity projects

When relevant, use installed Unity implementation/editor skills and repository conventions. Check serialized field and asset compatibility, scene/prefab references and .meta GUIDs, event subscription lifetime, destroyed-object handling, and Editor/runtime assembly boundaries. Inspect allocations and repeated searches in Update/FixedUpdate only where exercised by the feature. Follow the project's PR verification policy in AGENTS.md. Prefer scene and prefab inspection and focused Edit Mode tests when they cover the risk. Limit Play Mode checks to affected behavior that requires runtime execution. Compilation alone does not establish gameplay correctness. Apply project game-design rules if a fix requires a player-facing design decision; retain accepted tuning unless a change is authorized.

## Report

Use the user's language. State the outcome first, then briefly report:

- What was reviewed and fixed, with useful file links and rationale.
- Checks actually performed and their results; measured performance evidence if available.
- Remaining findings, blocked checks, and decisions needed, with severity and practical impact.

If no issues were found, say so without claiming exhaustive correctness. Do not describe the feature as fully tested or optimized when the relevant evidence is absent. Maintain project handoff/design records when repository rules require it; do not record suggestions as accepted decisions.
