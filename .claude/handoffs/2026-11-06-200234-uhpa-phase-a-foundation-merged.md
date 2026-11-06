# Handoff: UHPA phase A — foundation tasks 1–6 merged, healthy lab in progress

## Session Metadata
- Created: 2026-11-06 20:02:34
- Project: /Users/mike/.herdr/worktrees/Dark Fantasy/codex-uhpa-foundation
- Branch: feature/uhpa-foundation
- Session duration: ~10 hours (setup, review, roadmap, phase A tasks 1–6)

## Recent Commits (for context)
  - 9c914b3 merge: feature/uhpa-sole-points into phase A foundation
  - 03f9ecf merge: feature/uhpa-gait-cycle into phase A foundation
  - a04159b feat(uhpa): sole point calibration and portable rig fingerprint (task 5)
  - b8a7a79 merge: feature/uhpa-batched-queries into phase A foundation
  - d485d0c feat(uhpa): Playables + Burst animation pipeline (phase A task 3)

## Handoff Chain

- **Continues from**: [2026-11-06-103036-uhpa-complete-current-goal-transfer.md](./2026-11-06-103036-uhpa-complete-current-goal-transfer.md)
  - Previous title: Handoff UHPA finished current goal and prepared session transfer
- **Supersedes**: the previous handoff's plan (5.3b2 certification track) — replaced by docs/uhpa/ROADMAP.md revision 2.

## Current State Summary

Claude (Opus) is the UHPA lead; Codex gpt-6.1-sol subagents implement, Claude reviews every diff and runs Unity tests. Roadmap was revised to a vertical slice (A foundation → B terrain/stairs → C game-scene slice → D–I). Phase A tasks 1–6 are done, reviewed, merged into feature/uhpa-foundation and fully green in Unity 6000.5.10f1 batch mode (EditMode 284/284, PlayMode 181/181 for UHPA + playground assemblies). In progress: branch feature/uhpa-healthy-lab (Herdr worktree .../feature-uhpa-healthy-lab) where a Codex agent wires GaitCycle into the Playables job and ports the Healthy Locomotion Lab with an old/new pipeline toggle, a free-control route (WASD/Shift/Q-E/Space) and a batch video capture entry point. Nothing is pushed; all commits are local.

## Codebase Understanding

## Architecture Overview

- Package Packages/com.uhpa.animation (portable core) + Assets/UHPAPlayground (labs, adapters, tests).
- UHPA.Baked: UHPARigData (blittable profile data shared via ref-counted registry keyed by profile, revision, fingerprint and bind root scale) + UHPABodyRuntime (per-instance state).
- UHPA.Animation: UHPACharacter (MonoBehaviour) → UHPAAnimationGraph (PlayableGraph, one AnimationScriptPlayable) → UHPAAnimationJob (Burst IAnimationJob: bind baseline, rest pose, pelvis, two-bone IK, single weight blend). Input is UHPAPoseInput, filled each frame by an IUHPAMotionSource.
- UHPA.Gait: GaitCycle pure Burst-compatible math per docs/uhpa/specs/gait-cycle.md (not yet wired to the job on the foundation branch).
- UHPA.Contacts.Batched: UHPASurfaceQueryBatch (one SpherecastCommand batch per frame).
- UHPA.Validation (test-only, UNITY_INCLUDE_TESTS): frozen 5.3b2 trajectory certifier; UHPA.Playground.Validation holds lab helpers that use it.

## Critical Files

| File | Purpose | Relevance |
|------|---------|-----------|
| docs/uhpa/ROADMAP.md | Revised roadmap, open questions, branch-merge decision | Source of truth for order of work |
| docs/uhpa/plans/phase-a-foundation.md | Phase A tasks 1–8 and architecture rules | What remains (7, 8) |
| docs/uhpa/specs/gait-cycle.md | Lead-authored gait formulas | Basis of GaitCycle and tuning |
| Packages/com.uhpa.animation/Runtime/Animation/UHPAAnimationJob.cs | The pose job | Core of the new pipeline |
| Packages/com.uhpa.animation/Runtime/Animation/UHPACharacter.cs | Component; enables Animator, detaches humanoid Avatar while owning pose | Integration point |
| Packages/com.uhpa.animation/Runtime/Gait/GaitCycle.cs | Gait math | To be wired in task 7 |
| docs/uhpa/notes/phase-a-task-3.md | Pipeline notes | Ownership, lifetimes |
| docs/uhpa/notes/phase-a-task-5.md | Sole calibration numbers, stature vs joint span | Foot geometry facts |

## Key Patterns Discovered

- Lab prefabs keep their Animator disabled (old driver owns pose); a disabled Animator never evaluates graphs.
- Humanoid Avatars overwrite TransformStreamHandle writes (muscle-space solve); UHPA detaches them while it owns the pose.
- Animator.Rebind must run before BindStreamTransform (it invalidates handles).
- Never put [BurstCompile] on static helpers returning structs (BC1064 → Unity crash).
- AnimationStream starts from Animator defaults, not scene pose: cache a bind baseline and always write.
- RigBinding.Height is joint span, not visual stature (zombie: 1.06 m span vs 1.81 m stature).

## Work Completed

## Tasks Finished

- [x] Unity 6000.5.10f1 + MCP for Unity (HTTP 127.0.0.1:8080) set up; Codex CLI configured with unityMCP
- [x] Roadmap revision 2 and phase A plan (739b7aa)
- [x] Task 1 cleanup/freeze (24b1229), task 2 baked profile (628757a), gait spec (6923bea)
- [x] Task 3 pipeline (d485d0c), task 4 gait core (45ed88f), task 5 sole points + portable fingerprint (a04159b), task 6 batched queries (5632196)
- [x] Merged 4/5/6 into feature/uhpa-foundation; full suites green

## Files Modified

| File | Changes | Rationale |
|------|---------|-----------|
| Packages/com.uhpa.animation/Runtime/{Baked,Animation,Gait,Contacts/Batched}/ | New subsystems | Phase A tasks 2–6 |
| Packages/com.uhpa.animation/Editor/Analysis/RigFingerprint.cs | Content-hash fingerprint | GetAssetDependencyHash was machine-dependent |
| Packages/com.uhpa.animation/Validation/ | Frozen certifier moved here | Decision 2026-11-06 |
| docs/uhpa/* | Roadmap, plan, spec, notes | Light documentation process |

## Decisions Made

| Decision | Options Considered | Rationale |
|----------|-------------------|-----------|
| Freeze 5.3b2 certifier, vertical slice, Jobs+Burst now, light process | Continue certification / defer perf | User choice 2026-11-06 |
| Branch names feature/<name> | codex/<task> (AGENTS.md example) | User instruction |
| Game files from codex/project-snapshot-2026-11-05, team setup from procedural-locomotion when merging | Either branch wholesale | Same author (1nternetDirector = CrazySadBoi2005); snapshot is newer superset |
| Registry key includes bind root scale | Profile only | Metric data differs per scale |
| Degenerate bend hint → fallback plane in Burst solver | Bit parity with managed | Ill-conditioned; correctness over parity |
| Sole L/R tolerance 15%, stature-based foot length check | 10%, joint span | Generated meshes asymmetric; joint span ≠ stature |

## Pending Work

## Immediate Next Steps

1. Review the Codex result on feature/uhpa-healthy-lab, run UHPA EditMode + playground PlayMode there, fix, commit, merge into feature/uhpa-foundation.
2. Call the user to test the Healthy Locomotion Lab by hand (open the worktree project in Unity Hub; menu UHPA → Playground → Open Healthy Locomotion Lab; toggle «Конвейер: новый»; route «Свободное управление») and record videos with the batch capture command.
3. Port Slope and Platform labs (task 7 rest) using UHPASurfaceQueryBatch; then task 8 (54-body perf bench).

## Blockers/Open Questions

- [ ] Branch integration with procedural-locomotion before phase C (decision recorded in ROADMAP open questions).
- [ ] UHPA frame budget (≤2 ms main thread for 54 bodies is a hypothesis until task 8).
- [ ] Six game EditMode tests outside UHPA fail on this machine (MeshyZombie, GloomSprout, StoneCannon, RecoveryLiveIdle); not investigated.

## Deferred Items

- UHPA diagnostics improvements and OnEnable re-measure-from-current-pose concern (task 7 review).
- AGENTS.md Herdr example still says codex/<task>; fix during branch integration.

## Context for Resuming Agent

## Important Context

The user wants: Claude as lead, Codex gpt-6.1-sol subagents for implementation with lead-chosen effort, every diff reviewed and tests run in Unity before commit, parallel work in separate Herdr worktrees, immediate notification when something can be tested by eye/hand (with exact steps), plain-language explanations in parentheses for every technical term in replies (Russian), honest ETAs (code is fast; visual iteration is the bottleneck). Never push without being asked. Codex subagents tend to create handoff files and .md.meta files — delete them before committing.

## Assumptions Made

- Gait numbers in the spec are starting hypotheses to be tuned by video with the user.
- Main Unity editor is open on /Users/mike/Dark Fantasy (procedural-locomotion); batch tests run on worktree paths. If the user opens a worktree in the editor, batch runs there will be locked — use MCP instead.

## Potential Gotchas

- Unity batch runs write test artifacts into output/ and Assets/UHPAPlayground/Tests/Generated and touch ProjectSettings/ProjectSettings.asset; clean with git clean/checkout before committing.
- git stash -u with an ignored Library failed partially once; avoid stash in worktrees with Library.
- Each new worktree needs a Library copy (cp -cR from an existing worktree on APFS) to avoid a long import.

## Environment State

## Tools/Services Used

- Unity 6000.5.10f1 at /Applications/Unity/Hub/Editor/6000.5.10f1; batch tests via -runTests -assemblyNames.
- MCP for Unity server (uvx mcpforunityserver==10.1.0, HTTP 127.0.0.1:8080); Herdr server; Codex CLI 0.166.0.

## Active Processes

- MCP for Unity HTTP server and Herdr server started from the Claude session (background).

## Environment Variables

- UHPA_MCP_URL (used by tools/uhpa helper scripts)

## Related Resources

- docs/uhpa/ROADMAP.md
- docs/uhpa/plans/phase-a-foundation.md
- docs/uhpa/specs/gait-cycle.md
- docs/uhpa/notes/history-stages-1-5.md

---

**Security Reminder**: Before finalizing, run `validate_handoff.py` to check for accidental secret exposure.
